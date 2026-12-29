using System.Globalization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NewAccountingSystem.Server.Data;

namespace NewAccountingSystem.Server.Controllers;

[Authorize, ApiController, AutoValidateAntiforgeryToken]
[Route("api/stock-history")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class StockHistoryController(ApplicationDbContext db, PanelAccess access) : ControllerBase
{
    private static readonly TimeZoneInfo Kabul = TimeZoneInfo.FindSystemTimeZoneById("Asia/Kabul");

    private async Task<bool> Allowed() =>
        InventoryController.Manager(User) && (await access.For(User)).Contains("stockHistory");

    [HttpGet("options")]
    public async Task<IActionResult> Options(CancellationToken ct)
    {
        if (!await Allowed()) return Forbid();
        return Ok(new
        {
            items = await db.Items.Where(i => i.IsActive).OrderBy(i => i.ID)
                .Select(i => new { i.ID, name = i.NativeName }).ToListAsync(ct),
            warehouses = await db.WareHouses.Where(w => w.IsActive).OrderBy(w => w.ID)
                .Select(w => new { w.ID, w.Name }).ToListAsync(ct),
            types = await db.StockTransactionTypes.OrderBy(t => t.ID)
                .Select(t => new { t.ID, t.Name }).ToListAsync(ct)
        });
    }

    public sealed record Filters(DateOnly? StartDate, DateOnly? EndDate, int[]? ItemIds,
        int[]? StockIds, int[]? TransactionTypeIds);

    [HttpPost("search")]
    public async Task<IActionResult> Search(Filters filters, CancellationToken ct)
    {
        if (!await Allowed()) return Forbid();
        if (filters.StartDate is not { } start || filters.EndDate is not { } end ||
            start > end || end == DateOnly.MaxValue)
            return BadRequest(new { error = "historyDates" });

        // Stored timestamps are UTC. Include the entire last business day in Afghanistan.
        var from = TimeZoneInfo.ConvertTimeToUtc(start.ToDateTime(TimeOnly.MinValue), Kabul);
        var until = TimeZoneInfo.ConvertTimeToUtc(end.AddDays(1).ToDateTime(TimeOnly.MinValue), Kabul);
        var transactions = db.StockTransactions.AsNoTracking();
        if (filters.ItemIds is { Length: > 0 } items)
        {
            transactions = transactions.Where(t => items.Contains(t.StockBalance!.ItemID));
            if (!await transactions.AnyAsync(ct)) return BadRequest(new { error = "historyItems" });
        }
        if (filters.TransactionTypeIds is { Length: > 0 } types)
        {
            if (!await db.StockTransactionTypes.AnyAsync(t => types.Contains(t.ID), ct))
                return BadRequest(new { error = "historyTypes" });
            transactions = transactions.Where(t => types.Contains(t.TransactionID));
        }
        if (filters.StockIds is { Length: > 0 } warehouses)
        {
            if (!await db.WareHouses.AnyAsync(w => warehouses.Contains(w.ID), ct))
                return BadRequest(new { error = "historyWarehouses" });
            transactions = transactions.Where(t => warehouses.Contains(t.StockBalance!.WarehouseID));
        }

        transactions = transactions.Where(t => t.CreationDate >= from && t.CreationDate < until);
        var filtered = filters.ItemIds?.Length > 0 || filters.TransactionTypeIds?.Length > 0 || filters.StockIds?.Length > 0;
        var ordered = filtered
            ? transactions.OrderByDescending(t => t.CreationDate).ThenByDescending(t => t.ID)
            : transactions.OrderBy(t => t.ID);

        // A transaction records the entered quantity in its own unit, not the current balance.
        var rows = await ordered.Select(t => new
        {
            t.ID, item = t.StockBalance!.Item!.NativeName, typeId = t.TransactionID,
            typeName = t.Transaction!.Name, stockUnit = t.Unit!.SubUnit!.Name, t.Quantity,
            warehouse = t.StockBalance.Warehouse!.Name, t.CreationDate, t.Remarks
        }).ToListAsync(ct);
        return Ok(rows.Select(r => new
        {
            r.ID, r.item, r.typeId, r.typeName, r.stockUnit,
            quantity = r.Quantity.ToString(CultureInfo.InvariantCulture),
            r.warehouse, date = DateTime.SpecifyKind(r.CreationDate, DateTimeKind.Utc), r.Remarks
        }));
    }
}
