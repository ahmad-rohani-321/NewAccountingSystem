using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NewAccountingSystem.Server.Data;
using NewAccountingSystem.Server.Models.Accounts;
using NewAccountingSystem.Server.Models.Accounting;
using NewAccountingSystem.Server.Models.Identity;
using NewAccountingSystem.Server.Models.Inventory;
using NewAccountingSystem.Server.Models.Purchase;

namespace NewAccountingSystem.Server.Controllers;

[Authorize, ApiController, AutoValidateAntiforgeryToken]
[Route("api/purchases")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class PurchasesController(ApplicationDbContext db, PanelAccess access) : ControllerBase
{
    private string Actor => User.FindFirstValue(ClaimTypes.NameIdentifier)!;
    private static readonly TimeZoneInfo Kabul = TimeZoneInfo.FindSystemTimeZoneById("Asia/Kabul");
    private static DateTime Start(DateOnly date) => TimeZoneInfo.ConvertTimeToUtc(date.ToDateTime(TimeOnly.MinValue), Kabul);
    private static string N(decimal amount) => amount.ToString(CultureInfo.InvariantCulture);
    private BadRequestObjectResult Invalid(string error = "invalid") => BadRequest(new { error });
    private IQueryable<Purchase> Visible(HashSet<string> rights) => rights.Contains("allRecords")
        ? db.Purchases : db.Purchases.Where(x => x.CreatedByUserId == Actor);

    [HttpGet("options")]
    public async Task<IActionResult> Options()
    {
        if (!(await access.For(User)).Contains("purchases")) return Forbid();
        var accounts = await db.Accounts.Where(a => a.IsActive && (a.AccountTypeID == 1 || a.AccountTypeID == 2 ||
            a.AccountTypeID == 4 || a.AccountTypeID == 5)).OrderBy(a => a.ID)
            .Select(a => new { a.ID, a.Name, a.Code, type = a.AccountTypeID }).ToListAsync();
        var units = await db.UnitConversion.Where(u => u.Item!.IsActive && u.MainAmount > 0)
            .OrderBy(u => u.ID).Select(u => new { u.ID, u.ItemID, name = u.SubUnit!.Name, u.ExchangedAmount }).ToListAsync();
        var byItem = units.ToLookup(u => u.ItemID);
        var items = await db.Items.Where(i => i.IsActive).OrderBy(i => i.ID)
            .Select(i => new { i.ID, name = i.NativeName, i.SKU }).ToListAsync();
        return Ok(new
        {
            next = (await db.Purchases.MaxAsync(p => (int?)p.PurchaseNo) ?? 0) + 1,
            suppliers = accounts.Where(a => a.type >= 4), banks = accounts.Where(a => a.type <= 2),
            currencies = await db.Currencies.Where(c => c.IsActive).OrderByDescending(c => c.IsMainCurrency)
                .ThenBy(c => c.ID).Select(c => new { c.ID, name = c.CurrencyName }).ToListAsync(),
            items = items.Select(i => new { i.ID, i.name, i.SKU, units = byItem[i.ID] }),
            warehouses = await db.WareHouses.Where(w => w.IsActive).OrderBy(w => w.ID)
                .Select(w => new { w.ID, w.Name }).ToListAsync()
        });
    }

    private Task<bool> Account(int id, bool bank) => db.Accounts.AnyAsync(a => a.ID == id && a.IsActive &&
        (bank ? a.AccountTypeID == 1 || a.AccountTypeID == 2 : a.AccountTypeID == 4 || a.AccountTypeID == 5));

    [HttpGet("balance")]
    public async Task<IActionResult> Balance(int account, int currency)
    {
        if (!(await access.For(User)).Contains("purchases")) return Forbid();
        if (!await Account(account, false) && !await Account(account, true)) return Invalid();
        return Ok(new { balance = N(await db.AccountBalances.Where(b => b.AccountID == account && b.CurrencyID == currency)
            .OrderBy(b => b.ID).Select(b => b.Balance).FirstOrDefaultAsync()) });
    }

    [HttpGet]
    public async Task<IActionResult> List(int supplier, int currency, DateOnly? start, DateOnly? end)
    {
        var rights = await access.For(User);
        if (!rights.Contains("purchases")) return Forbid();
        if (start > end || end == DateOnly.MaxValue) return Invalid("historyDates");
        var query = Visible(rights);
        if (supplier > 0) query = query.Where(x => x.AccountID == supplier);
        if (currency > 0) query = query.Where(x => x.CurrencyID == currency);
        if (start.HasValue) query = query.Where(x => x.CreationDate >= Start(start.Value));
        if (end.HasValue) query = query.Where(x => x.CreationDate < Start(end.Value.AddDays(1)));
        return Ok(await query.OrderByDescending(p => p.CreationDate).ThenByDescending(p => p.ID).Select(p => new
        {
            p.ID, number = p.PurchaseNo, supplier = p.AccountID, currency = p.CurrencyID,
            account = p.Account!.Name, currencyName = p.Currency!.CurrencyName, p.Remarks,
            date = DateTime.SpecifyKind(p.CreationDate, DateTimeKind.Utc),
            totalAmount = N(p.TotalAmount), paid = N(p.ReceivedAmount), remainingAmount = N(p.RemainingAmount),
            held = p.IsHolded, stock = p.CanAffectStock, refunded = p.IsRefunded,
            lineCount = db.PurchaseDetails.Count(d => d.PurchaseID == p.ID)
        }).ToListAsync());
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> Details(int id)
    {
        var rights = await access.For(User);
        if (!rights.Contains("purchases")) return Forbid();
        if (!await Visible(rights).AnyAsync(p => p.ID == id)) return NotFound();
        return Ok(await db.PurchaseDetails.Where(d => d.PurchaseID == id).OrderBy(d => d.ID).Select(d => new
        {
            d.ID, item = d.ItemID, unit = d.UnitConversionID, warehouse = d.WarehouseID,
            itemName = d.Item!.NativeName, unitName = d.UnitConversion!.SubUnit!.Name, warehouseName = d.Warehouse!.Name,
            quantity = N(d.Quantity), unitPrice = N(d.PerPrice), totalAmount = N(d.TotalPrice), d.Remarks
        }).ToListAsync());
    }

    private async Task Post(int account, int currency, decimal debit, decimal credit, int type, string note, DateTime date)
    {
        var balance = await db.AccountBalances.OrderBy(a => a.ID)
            .FirstOrDefaultAsync(a => a.AccountID == account && a.CurrencyID == currency);
        if (balance == null)
        {
            balance = new AccountBalance { AccountID = account, CurrencyID = currency, CreatedByUserId = Actor, CreationDate = DateTime.UtcNow };
            db.AccountBalances.Add(balance);
        }
        balance.Balance += credit - debit;
        db.JournalEntries.Add(new JournalEntry
        {
            AccountBalance = balance, Balance = balance.Balance, Debit = debit, Credit = credit,
            CreatedByUserId = Actor, CreationDate = date, TransactionTypeID = type, Remarks = note, ChequePhoto = ""
        });
        await db.SaveChangesAsync();
    }

    private async Task<bool> Move(PurchaseDetails detail, decimal quantity, int type, DateTime date, string note,
        DateTime? balanceDate = null)
    {
        var unit = await db.UnitConversion.FindAsync(detail.UnitConversionID);
        if (unit == null || unit.ExchangedAmount == 0 || (type != 10 && unit.MainAmount == 0)) return false;
        var stock = await db.StockBalances.FirstOrDefaultAsync(b => b.ItemID == detail.ItemID && b.WarehouseID == detail.WarehouseID);
        if (stock == null)
        {
            if (type is 10 or 13) return false;
            stock = new StockBalance { ItemID = detail.ItemID, WarehouseID = detail.WarehouseID,
                CreatedByUserId = Actor, CreationDate = balanceDate ?? date, Remarks = note };
            db.StockBalances.Add(stock);
        }
        stock.Quantity += (type is 10 or 13 ? -quantity : quantity) / unit.ExchangedAmount;
        if (type != 10) stock.PurchaseBaseCurrencyPrice = detail.PerPrice / unit.MainAmount;
        db.StockTransactions.Add(new StockTransactions
        {
            StockBalance = stock, Quantity = quantity, TransactionID = type, UnitID = unit.ID,
            CreatedByUserId = Actor, CreationDate = date, Remarks = note
        });
        await db.SaveChangesAsync();
        return true;
    }

    public record Line(int Id, int Item, int Unit, int Warehouse,
        [property: System.Text.Json.Serialization.JsonRequired] decimal Quantity,
        [property: System.Text.Json.Serialization.JsonRequired] decimal UnitPrice,
        [property: System.Text.Json.Serialization.JsonRequired] decimal TotalAmount, decimal SalePrice, string? Remarks);
    public record Input(int Id, int Number, DateOnly Date, int Supplier, int Currency, int Bank, bool Held,
        bool Stock, decimal TotalAmount, decimal Paid, string? Remarks, List<Line> Lines);
    public record Settlement(int Bank, decimal Amount, string? Remarks);

    private void History(int number, string action) => db.UserHistories.Add(new UserHistory
    {
        CreationDate = DateTime.UtcNow, CreatedByUserId = Actor, ModelName = "purchases", Details = $"{action} #{number}"
    });

    [HttpPost]
    public async Task<IActionResult> Save(Input input)
    {
        var rights = await access.For(User);
        if (!rights.Contains("purchases")) return Forbid();
        await using var tx = await db.Database.BeginTransactionAsync();
        var edit = input.Id != 0;
        var p = edit ? await Visible(rights).SingleOrDefaultAsync(x => x.ID == input.Id) : new Purchase();
        if (p == null) return NotFound();
        if (edit && (!p.IsHolded || p.IsRefunded)) return Invalid("purchaseLocked");
        if (input.Date == default || input.Number <= 0 || input.Lines.Count == 0 || input.Lines.Any(d => d == null)) return Invalid();
        if (await db.Purchases.AnyAsync(x => x.ID != input.Id && x.PurchaseNo == input.Number)) return Invalid("purchaseDuplicate");
        if (!await Account(input.Supplier, false) || !await db.Currencies.AnyAsync(c => c.ID == input.Currency && c.IsActive)
            || input.Bank != 0 && !await Account(input.Bank, true)) return Invalid();
        if (input.Paid < 0 || input.Paid > input.TotalAmount || !input.Held && input.Paid > 0 && input.Bank == 0)
            return Invalid("purchasePaymentInvalid");
        var old = await db.PurchaseDetails.Where(d => d.PurchaseID == input.Id).ToDictionaryAsync(d => d.ID);
        var wasStock = edit && (!p.IsHolded || p.CanAffectStock);
        // Create and edit have different stock conditions in the reference.
        var affect = edit ? !input.Held || input.Stock : !input.Held && input.Stock;
        var now = DateTime.UtcNow;
        var date = input.Date == DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(now, Kabul)) ? now : Start(input.Date);
        try
        {
            if (input.TotalAmount != input.Lines.Sum(d => d.TotalAmount)) return Invalid("purchaseTotalInvalid");
            var unitIds = input.Lines.Select(d => d.Unit).Distinct().ToArray();
            var units = await db.UnitConversion.Where(u => unitIds.Contains(u.ID) && u.Item!.IsActive &&
                u.MainAmount > 0 && u.ExchangedAmount != 0).ToDictionaryAsync(u => u.ID);
            var warehouses = await db.WareHouses.Where(w => w.IsActive).Select(w => w.ID).ToListAsync();
            if (input.Lines.Any(d => d.SalePrice < 0 || !warehouses.Contains(d.Warehouse) ||
                !units.TryGetValue(d.Unit, out var unit) || unit.ItemID != d.Item)) return Invalid("purchaseLineInvalid");

            p.AccountID = input.Supplier;
            p.CurrencyID = input.Currency;
            p.PurchaseNo = input.Number;
            p.IsHolded = input.Held;
            p.CanAffectStock = input.Stock;
            p.CreationDate = date;
            p.CreatedByUserId = Actor;
            p.TotalAmount = input.TotalAmount;
            p.ReceivedAmount = input.Paid;
            p.RemainingAmount = input.TotalAmount - input.Paid;
            p.Remarks = input.Remarks ?? "";
            if (!edit) db.Purchases.Add(p);
            await db.SaveChangesAsync();
            if (!p.IsHolded)
            {
                var note = $"خرید نمبر: {p.PurchaseNo} | {p.Remarks}";
                await Post(p.AccountID, p.CurrencyID, p.TotalAmount, 0, 6, note, date);
                if (p.ReceivedAmount > 0)
                {
                    await Post(p.AccountID, p.CurrencyID, 0, p.ReceivedAmount, 6, note, edit ? now : date);
                    // Releasing a hold only credits the supplier in the reference edit action.
                    if (!edit) await Post(input.Bank, p.CurrencyID, p.ReceivedAmount, 0, 6, note, date);
                }
            }
            foreach (var line in input.Lines)
            {
                PurchaseDetails detail;
                if (line.Id == 0)
                {
                    detail = new PurchaseDetails { PurchaseID = p.ID, CreationDate = edit ? now : date, CreatedByUserId = Actor };
                }
                else if (!old.Remove(line.Id, out var found)) return Invalid("purchaseLineInvalid");
                else detail = found;

                var same = wasStock && affect && detail.ItemID == line.Item && detail.UnitConversionID == line.Unit &&
                    detail.WarehouseID == line.Warehouse;
                if (!same && wasStock && line.Id != 0 && detail.Quantity != 0 &&
                    !await Move(detail, detail.Quantity, 13, now, detail.Remarks ?? "")) return Invalid("purchaseStockMissing");
                var delta = same ? line.Quantity - detail.Quantity : line.Quantity;
                detail.ItemID = line.Item;
                detail.UnitConversionID = line.Unit;
                detail.WarehouseID = line.Warehouse;
                detail.PerPrice = line.UnitPrice;
                detail.TotalPrice = line.TotalAmount;
                detail.Quantity = line.Quantity;
                detail.Remarks = line.Remarks ?? "";
                if (line.Id == 0) db.PurchaseDetails.Add(detail);
                if (line.SalePrice > 0) db.ItemsPrices.Add(new ItemPrice
                {
                    ItemID = line.Item, SalePrice = line.SalePrice, CreatedByUserId = Actor,
                    CreationDate = date, Remarks = $"خرید نمبر {p.PurchaseNo}"
                });
                if (affect && (!edit || delta != 0))
                {
                    var subtract = same && delta < 0;
                    if (!await Move(detail, subtract ? -delta : delta, !edit ? 5 : subtract ? 13 : 6,
                        edit ? now : date, detail.Remarks, date)) return Invalid("purchaseStockMissing");
                }
            }
            foreach (var detail in old.Values)
            {
                if (wasStock && detail.Quantity != 0 && !await Move(detail, detail.Quantity, 13, now, detail.Remarks ?? ""))
                    return Invalid("purchaseStockMissing");
                db.PurchaseDetails.Remove(detail);
            }
            History(p.PurchaseNo, edit ? "تغییر" : "ثبت");
            await db.SaveChangesAsync();
            await tx.CommitAsync();
            return Ok(new { p.ID });
        }
        catch (ArithmeticException) { return Invalid(); }
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        var rights = await access.For(User);
        if (!rights.Contains("purchases")) return Forbid();
        await using var tx = await db.Database.BeginTransactionAsync();
        var purchase = await Visible(rights).SingleOrDefaultAsync(p => p.ID == id);
        if (purchase == null) return NotFound();
        if (!purchase.IsHolded || purchase.CanAffectStock || purchase.IsRefunded) return Invalid("purchaseLocked");
        db.PurchaseDetails.RemoveRange(await db.PurchaseDetails.Where(d => d.PurchaseID == id).ToListAsync());
        db.Purchases.Remove(purchase);
        History(purchase.PurchaseNo, "حذف");
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return NoContent();
    }

    [HttpPost("{id:int}/payment")]
    public Task<IActionResult> Payment(int id, Settlement input) => Settle(id, input, false);

    [HttpPost("{id:int}/refund")]
    public Task<IActionResult> Refund(int id, Settlement input) => Settle(id, input, true);

    private async Task<IActionResult> Settle(int id, Settlement input, bool refund)
    {
        var rights = await access.For(User);
        if (!rights.Contains("purchases")) return Forbid();
        await using var tx = await db.Database.BeginTransactionAsync();
        var p = await Visible(rights).SingleOrDefaultAsync(x => x.ID == id);
        if (p == null) return NotFound();
        if (p.IsRefunded) return Invalid("purchaseLocked");
        var amount = input.Amount;
        if (amount < 0 || !refund && amount == 0 || amount > (refund ? p.ReceivedAmount : p.RemainingAmount)
            || amount > 0 && !await Account(input.Bank, true)) return Invalid("purchasePaymentInvalid");
        var now = DateTime.UtcNow;
        var note = $"خرید نمبر {p.PurchaseNo} {(refund ? "" : "رسید")}| {input.Remarks}";
        try
        {
            if (!refund)
            {
                p.ReceivedAmount += amount;
                p.RemainingAmount = p.TotalAmount - p.ReceivedAmount;
                await Post(input.Bank, p.CurrencyID, amount, 0, 6, note, now);
                await Post(p.AccountID, p.CurrencyID, 0, amount, 6, note, now);
            }
            else
            {
                // Held returns only affect stock. The reference leaves their refund status unchanged.
                if (!p.IsHolded)
                {
                    await Post(p.AccountID, p.CurrencyID, 0, p.TotalAmount, 10, note, now);
                    if (amount > 0)
                    {
                        await Post(p.AccountID, p.CurrencyID, amount, 0, 10, note, now);
                        await Post(input.Bank, p.CurrencyID, 0, amount, 10, note, now);
                    }
                    p.RemainingAmount = p.TotalAmount - p.ReceivedAmount;
                    p.IsRefunded = true;
                }
                if (p.CanAffectStock)
                {
                    var lines = await db.PurchaseDetails.Where(d => d.PurchaseID == id).OrderBy(d => d.ID).ToListAsync();
                    foreach (var detail in lines)
                        if (!await Move(detail, detail.Quantity, 10, now, note)) return Invalid("purchaseStockMissing");
                }
            }
            await db.SaveChangesAsync();
            await tx.CommitAsync();
            return NoContent();
        }
        catch (ArithmeticException) { return Invalid(); }
    }
}
