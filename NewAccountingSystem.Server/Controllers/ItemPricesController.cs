using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NewAccountingSystem.Server.Data;
using NewAccountingSystem.Server.Models.Identity;
using NewAccountingSystem.Server.Models.Inventory;

namespace NewAccountingSystem.Server.Controllers;

[Authorize, ApiController, AutoValidateAntiforgeryToken]
[Route("api/item-prices")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class ItemPricesController(ApplicationDbContext db, PanelAccess access) : ControllerBase
{
    private async Task<bool> Allowed() =>
        AccountsController.Finance(User) && (await access.For(User)).Contains("itemPrices");

    [HttpGet]
    public async Task<IActionResult> List(CancellationToken ct)
    {
        if (!await Allowed()) return Forbid();
        var rows = await db.Items.Where(i => i.IsActive).OrderBy(i => i.NativeName).ThenBy(i => i.ID)
            .Select(i => new
            {
                i.ID, name = i.NativeName, i.SKU, i.ImageName, unit = i.Unit!.Name,
                price = db.ItemsPrices.Where(p => p.ItemID == i.ID).OrderByDescending(p => p.CreationDate)
                    .ThenByDescending(p => p.ID).Select(p => p.SalePrice).FirstOrDefault()
            }).ToListAsync(ct);
        return Ok(rows.Select(r => new
        {
            r.ID, r.name, r.SKU, r.unit, price = r.price.ToString(CultureInfo.InvariantCulture),
            photo = string.IsNullOrEmpty(r.ImageName) || r.ImageName == "default.png" ? null : $"/api/items/{r.ID}/image"
        }));
    }

    public record Input(decimal? Price);

    [HttpPost("{id:int}")]
    public async Task<IActionResult> Save(int id, Input input, CancellationToken ct)
    {
        if (!await Allowed()) return Forbid();
        if (input.Price is not decimal price || price < 0) return BadRequest(new { error = "priceInvalid" });
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var item = await db.Items.SingleOrDefaultAsync(i => i.ID == id && i.IsActive, ct);
        if (item == null) return BadRequest(new { error = "priceInactive" });
        var actor = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var now = DateTime.UtcNow;
        db.ItemsPrices.Add(new ItemPrice
        {
            ItemID = id, SalePrice = price, CreationDate = now, CreatedByUserId = actor,
            Remarks = "د اجناسو د قیمتونو له پاڼي څخه قیمت ثبت سو."
        });
        db.UserHistories.Add(new UserHistory
        {
            ModelName = "itemPrices", Details = item.NativeName + " · " + price.ToString(CultureInfo.InvariantCulture),
            CreationDate = now, CreatedByUserId = actor
        });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return NoContent();
    }
}
