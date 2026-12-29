using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NewAccountingSystem.Server.Data;
using NewAccountingSystem.Server.Models;
using NewAccountingSystem.Server.Models.Identity;

namespace NewAccountingSystem.Server.Controllers;

[ApiController, Authorize, AutoValidateAntiforgeryToken, Route("api/profile")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class ProfileController(ApplicationDbContext db, IWebHostEnvironment env,
    ILogger<ProfileController> logger) : ControllerBase
{
    private string Actor => User.FindFirstValue(ClaimTypes.NameIdentifier)!;
    private string Folder => Path.Combine(env.ContentRootPath, "App_Data", "Profiles");
    private static bool PhotoName(string name) => Regex.IsMatch(name, @"\A[a-f0-9]{32}\.(png|jpg|jpeg)\z");

    [HttpGet("photo/{name}")]
    public async Task<IActionResult> Photo(string name)
    {
        if (!PhotoName(name) || !await db.Users.AnyAsync(u => u.ProfilePhoto == name)) return NotFound();
        var path = Path.Combine(Folder, name);
        if (!System.IO.File.Exists(path)) return NotFound();
        Response.Headers.XContentTypeOptions = "nosniff";
        return PhysicalFile(path, name.EndsWith(".png") ? "image/png" : "image/jpeg");
    }

    [HttpGet("activity")]
    public async Task<IActionResult> Activity([FromQuery, Range(1, 200000000)] int page = 1)
    {
        var log = db.UserHistories.Where(x => x.CreatedByUserId == Actor);
        return Ok(new {
            total = await log.CountAsync(),
            rows = await log.OrderByDescending(x => x.ID).Skip((page - 1) * 10).Take(10)
                .Select(x => new { date = x.CreationDate, action = x.ModelName, x.Details }).ToListAsync()
        });
    }

    public record Details([Required, MaxLength(100)] string FirstName, [Required, MaxLength(100)] string LastName,
        [Required, RegularExpression(@"[a-zA-Z0-9._@+-]{1,100}")] string UserName,
        [Required, EmailAddress, MaxLength(254)] string Email, IFormFile? Photo, bool RemovePhoto);

    [HttpPost, RequestSizeLimit(600000)]
    public async Task<IActionResult> Update([FromForm] Details input, CancellationToken ct)
    {
        if (input.Photo != null && (input.RemovePhoto || !await ItemsController.ValidImage(input.Photo, 500000, ct)))
            return BadRequest(new { error = "itemImage" });
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var user = await db.Users.SingleAsync(u => u.Id == Actor, ct);
        var email = input.Email.Trim();
        if (await db.Users.AnyAsync(u => u.Id != Actor &&
            (EF.Functions.Collate(u.UserName!, "NOCASE") == input.UserName ||
             EF.Functions.Collate(u.Email!, "NOCASE") == email), ct)) return Conflict();
        user.FirstName = input.FirstName.Trim();
        user.LastName = input.LastName.Trim();
        user.UserName = input.UserName;
        user.Email = email;
        var old = user.ProfilePhoto;
        if (input.RemovePhoto) user.ProfilePhoto = "";
        string? added = null;
        try
        {
            if (input.Photo != null)
            {
                Directory.CreateDirectory(Folder);
                added = Guid.NewGuid().ToString("N") + Path.GetExtension(input.Photo.FileName).ToLowerInvariant();
                await using var output = new FileStream(Path.Combine(Folder, added), FileMode.CreateNew);
                await input.Photo.CopyToAsync(output, ct);
                user.ProfilePhoto = added;
            }
            await Save(user, "editProfile", tx);
        }
        catch
        {
            if (added != null) DeletePhoto(added);
            throw;
        }
        if (old != user.ProfilePhoto && PhotoName(old)) DeletePhoto(old);
        return await Renew(user);
    }

    private void DeletePhoto(string name)
    {
        try { System.IO.File.Delete(Path.Combine(Folder, name)); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        { logger.LogWarning(ex, "Could not remove obsolete profile image."); }
    }

    public record PasswordChange([Required] string CurrentPassword, [Required, StringLength(128, MinimumLength = 8)] string Password,
        [Required] string ConfirmPassword);

    [HttpPost("password"), RequestSizeLimit(8192)]
    public async Task<IActionResult> Password(PasswordChange input)
    {
        var password = input.Password;
        if (password != input.ConfirmPassword) return BadRequest(new { error = "passwordMismatch" });
        if (password == input.CurrentPassword || !password.Any(char.IsUpper) || !password.Any(char.IsLower) ||
            !password.Any(char.IsDigit) || password.All(char.IsLetterOrDigit))
            return BadRequest(new { error = "profilePasswordRule" });
        await using var tx = await db.Database.BeginTransactionAsync();
        var user = await db.Users.SingleAsync(u => u.Id == Actor);
        var hasher = new PasswordHasher<User>();
        if (user.PasswordHash == null || hasher.VerifyHashedPassword(user, user.PasswordHash, input.CurrentPassword)
            == PasswordVerificationResult.Failed) return BadRequest(new { error = "wrongCurrentPassword" });
        user.PasswordHash = hasher.HashPassword(user, password);
        await Save(user, "changePassword", tx);
        return await Renew(user);
    }

    private async Task Save(User user, string action, Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction tx)
    {
        db.UserHistories.Add(new UserHistory { CreatedByUserId = Actor, CreationDate = DateTime.UtcNow,
            ModelName = action, Details = user.UserName! });
        await db.SaveChangesAsync();
        await tx.CommitAsync();
    }

    private async Task<IActionResult> Renew(User user)
    {
        var session = await HttpContext.AuthenticateAsync();
        await AuthController.IssueCookie(HttpContext, user, session.Properties ?? new AuthenticationProperties());
        return NoContent();
    }
}
