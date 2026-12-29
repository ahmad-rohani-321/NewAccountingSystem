using System.Globalization;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NewAccountingSystem.Server.Data;
using NewAccountingSystem.Server.Inventory;
using NewAccountingSystem.Server.Models.Identity;
using NewAccountingSystem.Server.Models.Inventory;

namespace NewAccountingSystem.Server.Controllers;

[ApiController, Authorize, AutoValidateAntiforgeryToken]
[Route("api/items")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class ItemsController(ApplicationDbContext db, PanelAccess access, IWebHostEnvironment env) : ControllerBase
{
    private string Actor => User.FindFirstValue(ClaimTypes.NameIdentifier)!;
    private string Folder => Path.Combine(env.ContentRootPath, "App_Data", "ItemImages");
    private static string Number(decimal value) => value.ToString(CultureInfo.InvariantCulture);
    private async Task<bool> Allowed(bool write = false) =>
        (!write || InventoryController.Manager(User)) && (await access.For(User)).Contains("items");

    private void History(string action, string name) => db.UserHistories.Add(new UserHistory
    {
        ModelName = action, Details = name, CreationDate = DateTime.UtcNow, CreatedByUserId = Actor
    });

    [HttpGet]
    public async Task<IActionResult> List(CancellationToken ct)
    {
        if (!await Allowed()) return Forbid();
        var items = await db.Items.OrderBy(i => i.ID).Select(i => new
        {
            i.ID, name = i.NativeName, alias = i.AliasName, sku = i.SKU, serial = i.SerialNumber,
            i.Description, i.IsActive, i.MinimumQuantity, i.CategoryId, category = i.Category!.Name,
            i.UnitId, unit = i.Unit!.Name, i.ImageName,
            hasStock = db.StockBalances.Any(b => b.ItemID == i.ID)
        }).ToListAsync(ct);
        var max = items.Select(i => i.sku.Trim()).Where(s => s.StartsWith("ITM", StringComparison.OrdinalIgnoreCase))
            .Select(s => int.TryParse(s.AsSpan(3), out var n) && n > 0 ? n : 0).DefaultIfEmpty().Max();
        return Ok(new
        {
            nextNumber = (long)max + 1,
            items = items.Select(i => new
            {
                i.ID, i.name, i.alias, i.sku, i.serial, i.Description, i.IsActive,
                minimumQuantity = Number(i.MinimumQuantity), i.CategoryId, i.category, i.UnitId, i.unit, i.hasStock,
                photo = string.IsNullOrEmpty(i.ImageName) || i.ImageName == "default.png" ? null : $"/api/items/{i.ID}/image"
            })
        });
    }

    [HttpGet("{id:int}/image")]
    public async Task<IActionResult> Image(int id, CancellationToken ct)
    {
        var grants = await access.For(User);
        if (!grants.Contains("items") && !(AccountsController.Finance(User) && grants.Contains("itemPrices") &&
            await db.Items.AnyAsync(x => x.ID == id && x.IsActive, ct))) return Forbid();
        var file = await db.Items.Where(i => i.ID == id).Select(i => i.ImageName).FirstOrDefaultAsync(ct);
        if (string.IsNullOrEmpty(file) || Path.GetFileName(file) != file) return NotFound();
        var path = Path.Combine(Folder, file);
        if (!System.IO.File.Exists(path)) return NotFound();
        return PhysicalFile(path, Path.GetExtension(file).ToLowerInvariant() == ".png" ? "image/png" : "image/jpeg");
    }

    [HttpGet("options")]
    public async Task<IActionResult> Options(int? id, CancellationToken ct)
    {
        if (!await Allowed(true)) return Forbid();
        var conversions = await db.UnitConversion.Where(c => c.ItemID == id && c.MainUnitId == c.Item!.UnitId &&
                c.SubUnit!.IsActive && c.MainAmount > 0 && c.SubAmount > 0 && c.ExchangedAmount > 0)
            .OrderByDescending(c => c.SubUnitID == c.MainUnitId)
            .Select(c => new { c.ID, unitId = c.SubUnitID, name = c.SubUnit!.Name, c.MainAmount, c.SubAmount, c.Remarks })
            .ToListAsync(ct);
        return Ok(new
        {
            categories = await db.Categories.Where(x => x.IsActive).OrderBy(x => x.Name).Select(x => new { x.ID, x.Name }).ToListAsync(ct),
            units = await db.Units.Where(x => x.IsActive).OrderBy(x => x.Name).Select(x => new { x.ID, x.Name }).ToListAsync(ct),
            warehouses = await db.WareHouses.Where(x => x.IsActive).Select(x => new { x.ID, x.Name }).ToListAsync(ct),
            conversions = conversions.Select(c => new { c.ID, c.unitId, c.name, main = Number(c.MainAmount), sub = Number(c.SubAmount), c.Remarks })
        });
    }

    [HttpGet("template")]
    public async Task<IActionResult> Template(string language, CancellationToken ct)
    {
        if (!await Allowed(true)) return Forbid();
        var categories = await db.Categories.Where(x => x.IsActive).OrderBy(x => x.Name).ToListAsync(ct);
        var units = await db.Units.Where(x => x.IsActive).OrderBy(x => x.Name).ToListAsync(ct);
        return File(ItemImportWorkbook.Create(categories.Select(x => (x.ID, x.Name)), units.Select(x => (x.ID, x.Name)), language),
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "Items.xlsx");
    }

    [HttpPost("workbook")]
    public async Task<IActionResult> ReadWorkbook(IFormFile file)
    {
        if (!await Allowed(true)) return Forbid();
        if (file.Length is <= 0 or > ItemImportWorkbook.MaxFileSize ||
            !file.FileName.EndsWith(".xlsx", StringComparison.OrdinalIgnoreCase)) return BadRequest(new { error = "invalidWorkbook" });
        try
        {
            using var stream = file.OpenReadStream();
            var rows = ItemImportWorkbook.Read(stream);
            if (rows.Count > 0) return Ok(rows);
        }
        catch (Exception e) when (e is IOException or InvalidDataException or System.Xml.XmlException or ArgumentException) { }
        return BadRequest(new { error = "invalidWorkbook" });
    }

    [HttpPut("{id:int}/active")]
    public async Task<IActionResult> Activate(int id, [FromBody] bool active, CancellationToken ct)
    {
        if (!await Allowed(true)) return Forbid();
        var item = await db.Items.FindAsync([id], ct);
        if (item == null) return NotFound();
        item.IsActive = active;
        History(active ? "activateItem" : "deactivateItem", item.NativeName);
        await db.SaveChangesAsync(ct);
        return NoContent();
    }

    public record Conversion(int UnitId, decimal Main, decimal Sub, string? Remarks);
    public record Entry(string? Name, string? Alias, string? Sku, string? Serial, string? Description,
        decimal MinimumQuantity, int CategoryId, int UnitId, Conversion[]? Conversions);
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    internal static async Task<bool> ValidImage(IFormFile image, int maxBytes, CancellationToken ct)
    {
        if (image.Length < 8 || image.Length > maxBytes) return false;
        using var stream = image.OpenReadStream();
        var bytes = new byte[8];
        await stream.ReadExactlyAsync(bytes, ct);
        return Path.GetExtension(image.FileName).ToLowerInvariant() switch
        {
            ".png" => bytes.SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }),
            ".jpg" or ".jpeg" => bytes[0] == 255 && bytes[1] == 216 && bytes[2] == 255,
            _ => false
        };
    }

    [HttpPost]
    [HttpPut("{id:int}")]
    [RequestSizeLimit(32 * 1024 * 1024)]
    [RequestFormLimits(ValueLengthLimit = 6 * 1024 * 1024)]
    public async Task<IActionResult> Save([FromForm] string items, [FromForm] bool bulk, CancellationToken ct,
        [FromRoute] int? id = null)
    {
        if (!await Allowed(true)) return Forbid();
        Entry[]? rows;
        try { rows = JsonSerializer.Deserialize<Entry[]>(items, JsonOptions); }
        catch (JsonException) { return BadRequest(new { error = "invalid" }); }
        if (rows is not { Length: > 0 and <= ItemImportWorkbook.MaxRows } || (!bulk && rows.Length != 1) ||
            (bulk && id != null)) return BadRequest(new { error = "itemLimit" });

        var files = new Dictionary<int, IFormFile>();
        if (Request.Form.Files.Sum(f => f.Length) > 25 * 1024 * 1024) return BadRequest(new { error = "imageTotal" });
        foreach (var image in Request.Form.Files)
        {
            if (!int.TryParse(image.Name, out var index) || index < 0 || index >= rows.Length ||
                !files.TryAdd(index, image) || !await ValidImage(image, bulk ? 5 * 1024 * 1024 : 500000, ct))
                return BadRequest(new { error = bulk ? "bulkImage" : "itemImage", row = index + 1 });
        }

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var existing = await db.Items.Where(i => i.ID != id)
            .Select(i => new { i.NativeName, i.SKU, i.SerialNumber }).ToListAsync(ct);
        var comparer = bulk ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;
        var names = existing.Select(i => i.NativeName.Trim()).ToHashSet(comparer);
        var codes = existing.Select(i => i.SKU.Trim()).ToHashSet(comparer);
        var serials = existing.Select(i => i.SerialNumber.Trim()).ToHashSet(comparer);
        var categories = await db.Categories.Where(c => c.IsActive).Select(c => c.ID).ToListAsync(ct);
        var units = await db.Units.Where(u => u.IsActive).Select(u => u.ID).ToListAsync(ct);
        var uploads = new List<(IFormFile Image, string Path)>();
        var now = DateTime.UtcNow;
        for (int index = 0; index < rows.Length; index++)
        {
            IActionResult Invalid(string error) => BadRequest(new { row = index + 1, error });
            var row = rows[index];
            if (row == null || string.IsNullOrWhiteSpace(row.Name) || string.IsNullOrWhiteSpace(row.Sku) ||
                row.MinimumQuantity < 0 || !categories.Contains(row.CategoryId) || !units.Contains(row.UnitId))
                return Invalid("itemRequired");
            var name = row.Name.Trim();
            var code = row.Sku.Trim();
            var serial = row.Serial?.Trim() ?? "";
            if (!names.Add(name)) return Invalid("itemNameExists");
            if (!codes.Add(code)) return Invalid("itemCodeExists");
            if (serial.Length > 0 && !serials.Add(serial)) return Invalid("serialExists");

            var item = id == null ? new Item { ImageName = "default.png" } : await db.Items.FindAsync([id.Value], ct);
            if (item == null) return NotFound();
            if (id == null) db.Items.Add(item);
            item.NativeName = name;
            item.AliasName = row.Alias?.Trim() ?? "";
            item.SKU = code;
            item.SerialNumber = serial;
            item.Description = row.Description?.Trim() ?? "";
            item.CategoryId = row.CategoryId;
            item.UnitId = row.UnitId;
            item.MinimumQuantity = row.MinimumQuantity;
            item.IsActive = true;
            item.CreatedByUserId = Actor;
            item.CreationDate = now;
            if (files.TryGetValue(index, out var file))
            {
                item.ImageName = Guid.NewGuid().ToString("N") + Path.GetExtension(file.FileName).ToLowerInvariant();
                uploads.Add((file, Path.Combine(Folder, item.ImageName)));
            }

            var conversions = row.Conversions ?? [];
            var used = new HashSet<int> { row.UnitId };
            if ((bulk && conversions.Length > ItemImportWorkbook.MaxConversions) ||
                conversions.Any(c => c == null || !units.Contains(c.UnitId) || !used.Add(c.UnitId) ||
                    c.Main <= 0 || c.Sub <= 0))
                return Invalid("invalidConversion");
            var previous = id == null ? [] : await db.UnitConversion.Where(c => c.ItemID == id).ToListAsync(ct);
            if (previous.Count > 0)
            {
                // Never cascade a conversion removal into a posted transaction.
                var referenced = await db.UnitConversion.Where(c => c.ItemID == id &&
                    (db.StockTransactions.Any(t => t.UnitID == c.ID) ||
                     db.PurchaseDetails.Any(p => p.UnitConversionID == c.ID) ||
                     db.SalesDetails.Any(s => s.UnitConversionID == c.ID)))
                    .Select(c => c.ID).ToListAsync(ct);
                foreach (var old in previous)
                {
                    var selected = used.Contains(old.SubUnitID);
                    if (!selected && !units.Contains(old.SubUnitID) && old.MainUnitId == row.UnitId) continue;
                    if (referenced.Contains(old.ID))
                    {
                        var current = conversions.FirstOrDefault(c => c.UnitId == old.SubUnitID);
                        if (!selected || old.MainUnitId != row.UnitId ||
                            old.MainAmount != (current?.Main ?? 1) || old.SubAmount != (current?.Sub ?? 1))
                            return Invalid("conversionInUse");
                    }
                    if (!selected) db.UnitConversion.Remove(old);
                }
            }
            foreach (var c in conversions.Prepend(new Conversion(row.UnitId, 1, 1, "")))
            {
                var link = previous.FirstOrDefault(x => x.SubUnitID == c.UnitId);
                if (link == null)
                {
                    link = new UnitConversion { Item = item, SubUnitID = c.UnitId, CreatedByUserId = Actor, CreationDate = now };
                    db.UnitConversion.Add(link);
                }
                link.MainUnitId = row.UnitId;
                link.MainAmount = c.Main;
                link.SubAmount = c.Sub;
                link.Remarks = c.Remarks?.Trim() ?? "";
                try { link.ExchangedAmount = c.Sub / c.Main; }
                catch (OverflowException) { return Invalid("invalidConversion"); }
                if (c.Main > 0 && link.ExchangedAmount <= 0) return Invalid("invalidConversion");
            }
            History(id == null ? "createItem" : "editItem", name);
        }

        var written = new List<string>();
        try
        {
            if (uploads.Count > 0) Directory.CreateDirectory(Folder);
            foreach (var upload in uploads)
            {
                await using var stream = System.IO.File.Open(upload.Path, FileMode.CreateNew, FileAccess.Write);
                written.Add(upload.Path);
                await upload.Image.CopyToAsync(stream, ct);
            }
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }
        catch
        {
            foreach (var path in written) System.IO.File.Delete(path);
            throw;
        }
        return Ok(new { count = rows.Length });
    }

    public record StockRow(int ConversionId, int WarehouseId, decimal Quantity, decimal Price, string? Remarks);

    [HttpPost("{id:int}/opening")]
    public async Task<IActionResult> Opening(int id, StockRow[] rows, CancellationToken ct)
    {
        if (!await Allowed(true)) return Forbid();
        if (rows.Length == 0) return BadRequest(new { error = "stockRequired" });
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var item = await db.Items.FindAsync([id], ct);
        if (item == null) return NotFound();
        if (await db.StockBalances.AnyAsync(x => x.ItemID == id, ct))
            return Conflict(new { error = "alreadyStocked" });
        var warehouses = await db.WareHouses.Where(w => w.IsActive).Select(w => w.ID).ToListAsync(ct);
        var conversions = await db.UnitConversion.Where(c => c.ItemID == id && c.MainUnitId == item.UnitId &&
                c.SubUnit!.IsActive && c.MainAmount > 0 && c.SubAmount > 0 && c.ExchangedAmount > 0)
            .ToDictionaryAsync(c => c.ID, ct);
        var now = DateTime.UtcNow;
        for (var i = 0; i < rows.Length; i++)
        {
            var row = rows[i];
            if (row == null || row.Quantity <= 0 || !warehouses.Contains(row.WarehouseId) ||
                !conversions.TryGetValue(row.ConversionId, out var conversion))
                return BadRequest(new { error = "stockRequired", row = i + 1 });
            var balance = new StockBalance
            {
                ItemID = id, WarehouseID = row.WarehouseId, Remarks = row.Remarks ?? "",
                CreatedByUserId = Actor, CreationDate = now
            };
            try
            {
                balance.Quantity = Math.Round(row.Quantity / conversion.ExchangedAmount, 3);
                balance.PurchaseBaseCurrencyPrice = row.Price > 0 ? Math.Round(row.Price / conversion.MainAmount, 3) : 0;
            }
            catch (OverflowException) { return BadRequest(new { error = "invalid", row = i + 1 }); }
            db.StockTransactions.Add(new StockTransactions
            {
                StockBalance = balance, TransactionID = 1, UnitID = conversion.ID, Quantity = row.Quantity,
                CreatedByUserId = Actor, CreationDate = now, Remarks = balance.Remarks
            });
        }
        History("openingStock", item.NativeName);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return NoContent();
    }
}
