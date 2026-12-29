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
[Route("api/stock-items")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class StockItemsController(ApplicationDbContext db, PanelAccess access) : ControllerBase
{
    private static readonly TimeZoneInfo Kabul = TimeZoneInfo.FindSystemTimeZoneById("Asia/Kabul");
    private string Actor => User.FindFirstValue(ClaimTypes.NameIdentifier)!;
    private static string Number(decimal value) => value.ToString(CultureInfo.InvariantCulture);
    private async Task<bool> Allowed(string key = "stock") =>
        InventoryController.Manager(User) && (await access.For(User)).Contains(key);

    [HttpGet]
    public async Task<IActionResult> List(CancellationToken ct)
    {
        if (!await Allowed()) return Forbid();
        var balances = await db.StockBalances.Where(b => b.Quantity > 0).OrderBy(b => b.ID)
            .Select(b => new
            {
                b.ID, itemId = b.ItemID, item = b.Item!.NativeName, unit = b.Item.Unit!.Name,
                warehouseId = b.WarehouseID, warehouse = b.Warehouse!.Name, b.Quantity, b.PurchaseBaseCurrencyPrice
            }).ToListAsync(ct);
        // The displayed sum covers all positive balances, but the action and price use the first one.
        return Ok(balances.GroupBy(b => (b.itemId, b.warehouseId)).Select(group =>
        {
            var first = group.First();
            return new
            {
                first.ID, first.itemId, first.item, first.unit, first.warehouseId, first.warehouse,
                quantity = Number(group.Sum(b => b.Quantity)), available = Number(first.Quantity),
                stockPrice = Number(first.PurchaseBaseCurrencyPrice)
            };
        }));
    }

    [HttpGet("minimum")]
    public async Task<IActionResult> Minimum(CancellationToken ct)
    {
        if (!await Allowed("minAlerts")) return Forbid();
        // Alerts are evaluated on individual balances, before any warehouse grouping.
        var alerts = await db.StockBalances.Where(b => b.Quantity > 0 && b.Item!.MinimumQuantity > 0 &&
                b.Quantity <= b.Item.MinimumQuantity).OrderBy(b => b.ID)
            .Select(b => new
            {
                b.ID, itemId = b.ItemID, item = b.Item!.NativeName, unit = b.Item.Unit!.Name,
                warehouseId = b.WarehouseID, warehouse = b.Warehouse!.Name, b.Quantity, b.Item.MinimumQuantity
            }).ToListAsync(ct);
        return Ok(alerts.Select(b => new
        {
            b.ID, b.itemId, b.item, b.unit, b.warehouseId, b.warehouse,
            quantity = Number(b.Quantity), minimumQuantity = Number(b.MinimumQuantity)
        }));
    }

    private IQueryable<UnitConversion> Conversions() => db.UnitConversion.Where(c =>
        c.MainUnitId == c.Item!.UnitId && c.SubUnit!.IsActive && c.MainAmount > 0 && c.ExchangedAmount > 0);

    [HttpGet("options")]
    public async Task<IActionResult> Options(CancellationToken ct)
    {
        if (!await Allowed()) return Forbid();
        return Ok(new
        {
            items = await db.Items.Where(x => x.IsActive).OrderBy(x => x.ID)
                .Select(x => new { x.ID, name = x.NativeName }).ToListAsync(ct),
            warehouses = await db.WareHouses.Where(x => x.IsActive).OrderBy(x => x.ID)
                .Select(x => new { x.ID, x.Name }).ToListAsync(ct),
            types = await db.StockTransactionTypes.Where(x => x.ID == 3 || x.ID == 9)
                .Select(x => new { x.ID, x.Name }).ToListAsync(ct),
            units = await Conversions().OrderByDescending(c => c.MainUnitId == c.SubUnitID)
                .Select(c => new { c.ID, itemId = c.ItemID, name = c.SubUnit!.Name }).ToListAsync(ct)
        });
    }

    public record Movement(int ItemId, int ConversionId, int WarehouseId, decimal Quantity, decimal Price,
        string? Remarks, DateOnly? Date, int TypeId);

    private static DateTime RecordedAt(DateOnly date, DateTime now) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(now, Kabul)) == date
            ? now : TimeZoneInfo.ConvertTimeToUtc(date.ToDateTime(TimeOnly.MinValue), Kabul);

    private void Record(StockBalance balance, Movement row, int type, DateTime date)
    {
        db.StockTransactions.Add(new StockTransactions
        {
            StockBalance = balance, TransactionID = type, UnitID = row.ConversionId,
            Quantity = row.Quantity, Remarks = row.Remarks ?? "", CreatedByUserId = Actor, CreationDate = date
        });
    }

    private void Audit(string action, string description) => db.UserHistories.Add(new UserHistory
    {
        ModelName = action, Details = description, CreationDate = DateTime.UtcNow, CreatedByUserId = Actor
    });

    [HttpPost("entries")]
    public async Task<IActionResult> Entries(Movement[] rows, CancellationToken ct)
    {
        if (!await Allowed()) return Forbid();
        if (rows.Length == 0 || rows.Any(x => x == null)) return BadRequest(new { error = "stockRequired" });
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var ids = rows.Select(r => r.ConversionId).Distinct().ToArray();
        var conversions = await Conversions().Where(c => ids.Contains(c.ID) && c.Item!.IsActive)
            .ToDictionaryAsync(c => c.ID, ct);
        var warehouses = await db.WareHouses.Where(w => w.IsActive).Select(w => w.ID).ToListAsync(ct);
        var now = DateTime.UtcNow;
        for (var i = 0; i < rows.Length; i++)
        {
            var row = rows[i];
            if (row.Date == null || row.Quantity <= 0 || !warehouses.Contains(row.WarehouseId) ||
                !conversions.TryGetValue(row.ConversionId, out var unit) || unit.ItemID != row.ItemId)
                return BadRequest(new { error = "stockEntryRequired", row = i + 1 });
            var date = RecordedAt(row.Date.Value, now);
            var balance = new StockBalance
            {
                ItemID = row.ItemId, WarehouseID = row.WarehouseId, CreatedByUserId = Actor,
                Remarks = row.Remarks ?? "", CreationDate = date
            };
            try
            {
                balance.Quantity = Math.Round(row.Quantity / unit.ExchangedAmount, 3);
                balance.PurchaseBaseCurrencyPrice = row.Price > 0 ? Math.Round(row.Price / unit.MainAmount, 3) : 0;
            }
            catch (OverflowException) { return BadRequest(new { error = "invalid", row = i + 1 }); }
            Record(balance, row, 1, date);
        }
        Audit("newStock", rows.Length.ToString(CultureInfo.InvariantCulture));
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return NoContent();
    }

    [HttpPost("{id:int}/transfer")]
    public Task<IActionResult> Transfer(int id, Movement row, CancellationToken ct) => Move(id, row, true, ct);

    [HttpPost("{id:int}/withdraw")]
    public Task<IActionResult> Withdraw(int id, Movement row, CancellationToken ct) => Move(id, row, false, ct);

    private async Task<IActionResult> Move(int id, Movement row, bool transfer, CancellationToken ct)
    {
        if (!await Allowed()) return Forbid();
        if (row.Date == null || row.Quantity <= 0 || string.IsNullOrWhiteSpace(row.Remarks) ||
            (!transfer && row.TypeId is not (3 or 9))) return BadRequest(new { error = "stockMoveRequired" });

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var source = await db.StockBalances.Include(b => b.Item).SingleOrDefaultAsync(b => b.ID == id, ct);
        if (source == null || source.Quantity <= 0) return Conflict(new { error = "stockInsufficient" });
        var unit = await Conversions().SingleOrDefaultAsync(c => c.ID == row.ConversionId && c.ItemID == source.ItemID, ct);
        if (unit == null || source.ItemID != row.ItemId) return BadRequest(new { error = "stockMoveRequired" });
        if (transfer && (row.WarehouseId == source.WarehouseID ||
            !await db.WareHouses.AnyAsync(w => w.ID == row.WarehouseId && w.IsActive, ct)))
            return BadRequest(new { error = "stockDestination" });

        decimal quantity;
        try { quantity = Math.Round(row.Quantity / unit.ExchangedAmount, 3); }
        catch (OverflowException) { return BadRequest(new { error = "invalid" }); }
        if (source.Quantity < quantity) return Conflict(new { error = "stockInsufficient" });

        var date = RecordedAt(row.Date.Value, DateTime.UtcNow);
        source.Quantity -= quantity;
        Record(source, row, transfer ? 4 : row.TypeId, date);
        if (transfer)
        {
            var destination = new StockBalance
            {
                ItemID = source.ItemID, WarehouseID = row.WarehouseId, Quantity = quantity,
                PurchaseBaseCurrencyPrice = source.PurchaseBaseCurrencyPrice, Remarks = row.Remarks,
                CreatedByUserId = Actor, CreationDate = date
            };
            Record(destination, row, 12, date);
        }
        Audit(transfer ? "transferStock" : "movement" + row.TypeId, source.Item!.NativeName);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return NoContent();
    }
}
