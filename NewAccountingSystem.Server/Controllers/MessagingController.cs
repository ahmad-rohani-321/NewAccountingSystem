using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NewAccountingSystem.Server.Data;
using NewAccountingSystem.Server.Models;
using NewAccountingSystem.Server.Models.Messaging;

namespace NewAccountingSystem.Server.Controllers;

[ApiController, Authorize, AutoValidateAntiforgeryToken]
[Route("api/messaging")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class MessagingController(ApplicationDbContext db) : ControllerBase
{
    private const int ImageLimit = 5 * 1024 * 1024;
    private const int PageSize = 40;
    private string Actor => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

    // Each recipient has an independent copy. Never accept a sender ID from the client.
    private IQueryable<MessageDetails> Visible => db.MessageDetails.AsNoTracking().Where(d =>
        d.Message != null && d.Message.CreatedByUserId == d.CreatedByUserId &&
        (d.CreatedByUserId == Actor || d.Message.ToUser == Actor));

    [HttpGet("unread")]
    public async Task<IActionResult> Unread(CancellationToken ct) =>
        Ok(new { unread = await Visible.CountAsync(d => d.CreatedByUserId != Actor && !d.IsRead, ct) });

    [HttpGet("conversations")]
    public async Task<IActionResult> Conversations(CancellationToken ct)
    {
        var summaries = await Visible.GroupBy(d => d.CreatedByUserId == Actor ? d.Message!.ToUser : d.CreatedByUserId)
            .Select(g => new { peer = g.Key, latest = g.Max(d => d.ID), count = g.Count(),
                unread = g.Count(d => d.CreatedByUserId != Actor && !d.IsRead) })
            .OrderByDescending(g => g.latest).ToListAsync(ct);
        var peers = summaries.Select(x => x.peer).ToArray();
        var contacts = await db.Users.AsNoTracking()
            .Where(u => u.Id != Actor && (u.IsActive || peers.Contains(u.Id)))
            .OrderBy(u => u.FirstName).ThenBy(u => u.LastName)
            .Select(u => new { u.Id, name = u.FirstName + " " + u.LastName, u.UserName, u.ProfilePhoto, canSend = u.IsActive }).ToListAsync(ct);
        var ids = summaries.Select(s => s.latest).ToArray();
        var previews = await Visible.Where(d => ids.Contains(d.ID)).Select(d => new
        {
            d.ID, d.CreationDate, mine = d.CreatedByUserId == Actor,
            text = d.MessageType == MessageTypes.Text ? d.MessageText!.Substring(0, 96) : null
        }).ToDictionaryAsync(d => d.ID, ct);
        return Ok(new { contacts, unread = summaries.Sum(s => s.unread),
            conversations = summaries.Select(s => new { s.peer, s.count, s.unread, last = previews.GetValueOrDefault(s.latest) }) });
    }

    [HttpGet("history")]
    public async Task<IActionResult> History(string peer, int? before, int? after, CancellationToken ct)
    {
        if (peer == Actor || (before.HasValue && after.HasValue)) return BadRequest();
        var query = Visible.Where(d => (d.CreatedByUserId == Actor && d.Message!.ToUser == peer) ||
            (d.CreatedByUserId == peer && d.Message!.ToUser == Actor));
        if (before.HasValue) query = query.Where(d => d.ID < before);
        if (after.HasValue) query = query.Where(d => d.ID > after);
        var ordered = after.HasValue ? query.OrderBy(d => d.ID) : query.OrderByDescending(d => d.ID);
        var items = await ordered.Take(PageSize + 1).Select(d => new
        {
            id = d.ID, mine = d.CreatedByUserId == Actor, d.CreationDate,
            text = d.MessageType == MessageTypes.Text ? d.MessageText : null,
            image = d.MessageType == MessageTypes.Image
        }).ToListAsync(ct);
        return Ok(new { items = items.Take(PageSize).OrderBy(d => d.id), more = items.Count > PageSize });
    }

    [HttpPost("read")]
    public async Task<IActionResult> Read([FromForm] string peer, [FromForm] int through, CancellationToken ct)
    {
        await db.MessageDetails.Where(d => d.Message!.ToUser == Actor && d.Message.CreatedByUserId == peer &&
            d.CreatedByUserId == peer && !d.IsRead && d.ID <= through)
            .ExecuteUpdateAsync(updates => updates.SetProperty(d => d.IsRead, true), ct);
        return NoContent();
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var detail = await Visible.SingleOrDefaultAsync(d => d.ID == id && d.CreatedByUserId == Actor, ct);
        if (detail == null) return NotFound();
        await db.MessageDetails.Where(d => d.ID == id).ExecuteDeleteAsync(ct);
        await db.Messages.Where(m => m.ID == detail.MessageId && !db.MessageDetails.Any(d => d.MessageId == m.ID))
            .ExecuteDeleteAsync(ct);
        await transaction.CommitAsync(ct);
        return NoContent();
    }

    private static string? ImageType(byte[] bytes) => bytes switch
    {
        [137, 80, 78, 71, 13, 10, 26, 10, ..] => "image/png",
        [255, 216, 255, ..] => "image/jpeg",
        [71, 73, 70, 56, 55 or 57, 97, ..] => "image/gif",
        [82, 73, 70, 70, _, _, _, _, 87, 69, 66, 80, ..] => "image/webp",
        _ => null
    };

    [HttpGet("image/{id:int}")]
    public async Task<IActionResult> Image(int id, CancellationToken ct)
    {
        var encoded = await Visible.Where(d => d.ID == id && d.MessageType == MessageTypes.Image)
            .Select(d => d.MessageText).SingleOrDefaultAsync(ct);
        if (encoded == null) return NotFound();
        byte[] bytes;
        try { bytes = Convert.FromBase64String(encoded[(encoded.IndexOf(';') + 1)..]); }
        catch (FormatException) { return NotFound(); }
        var type = ImageType(bytes);
        if (type == null) return NotFound();
        Response.Headers["X-Content-Type-Options"] = "nosniff";
        Response.Headers["Content-Security-Policy"] = "default-src 'none'; sandbox";
        return File(bytes, type);
    }

    [HttpPost("send"), RequestSizeLimit(ImageLimit + 65536)]
    public async Task<IActionResult> Send([FromForm] string[] recipients, [FromForm] string? text,
        [FromForm] IFormFile? image, CancellationToken ct)
    {
        var targets = recipients.Distinct().ToArray();
        if (targets.Length is 0 or > 20 || targets.Contains(Actor) ||
            await db.Users.CountAsync(u => u.IsActive && targets.Contains(u.Id), ct) != targets.Length)
            return BadRequest();
        text = text?.Trim();
        if (string.IsNullOrEmpty(text) == (image == null) || text?.Length > 4000) return BadRequest();
        if (image != null)
        {
            if (image.Length is <= 0 or > ImageLimit) return BadRequest();
            using var stream = new MemoryStream((int)image.Length);
            await image.CopyToAsync(stream, ct);
            var bytes = stream.GetBuffer();
            var mime = ImageType(bytes);
            if (mime == null) return BadRequest();
            text = mime + ";" + Convert.ToBase64String(bytes, 0, (int)stream.Length);
        }
        var now = DateTime.UtcNow;
        db.MessageDetails.AddRange(targets.Select(recipient => new MessageDetails
        {
            Message = new Messages { CreatedByUserId = Actor, ToUser = recipient, CreationDate = now },
            CreatedByUserId = Actor, CreationDate = now, MessageText = text,
            MessageType = image == null ? MessageTypes.Text : MessageTypes.Image
        }));
        await db.SaveChangesAsync(ct);
        return NoContent();
    }
}
