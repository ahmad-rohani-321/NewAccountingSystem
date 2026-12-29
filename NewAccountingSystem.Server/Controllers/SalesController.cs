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
using NewAccountingSystem.Server.Models.Sales;

namespace NewAccountingSystem.Server.Controllers;

[Authorize, ApiController, AutoValidateAntiforgeryToken]
[Route("api/sales")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class SalesController(ApplicationDbContext db, PanelAccess access) : ControllerBase
{
    private string Actor => User.FindFirstValue(ClaimTypes.NameIdentifier)!;
    private static readonly TimeZoneInfo Kabul = TimeZoneInfo.FindSystemTimeZoneById("Asia/Kabul");
    private static DateTime Start(DateOnly date) => TimeZoneInfo.ConvertTimeToUtc(date.ToDateTime(TimeOnly.MinValue), Kabul);
    private static string N(decimal amount) => amount.ToString(CultureInfo.InvariantCulture);
    private BadRequestObjectResult Invalid(string error = "invalid") => BadRequest(new { error });
    private IQueryable<Sales> Visible(HashSet<string> rights) => rights.Contains("allRecords")
        ? db.Sales : db.Sales.Where(x => x.CreatedByUserId == Actor);

    [HttpGet("options")]
    public async Task<IActionResult> Options()
    {
        if (!(await access.For(User)).Contains("sales")) return Forbid();
        var accounts = await db.Accounts.Where(a => a.IsActive && (a.AccountTypeID == 1 || a.AccountTypeID == 2 ||
            a.AccountTypeID == 3 || a.AccountTypeID == 4 || a.AccountTypeID == 5)).OrderBy(a => a.ID)
            .Select(a => new { a.ID, a.Name, a.Code, type = a.AccountTypeID }).ToListAsync();
        var units = await db.UnitConversion.Where(u => u.Item!.IsActive && u.MainAmount > 0)
            .OrderBy(u => u.ID).Select(u => new { u.ID, u.ItemID, name = u.SubUnit!.Name, mainAmount = N(u.MainAmount) }).ToListAsync();
        var byItem = units.ToLookup(u => u.ItemID);
        var items = await db.Items.Where(i => i.IsActive).OrderBy(i => i.ID)
            .Select(i => new { i.ID, name = i.NativeName, i.SKU }).ToListAsync();
        return Ok(new
        {
            next = (await db.Sales.MaxAsync(p => (int?)p.SaleNo) ?? 0) + 1,
            // The list's person filter calls GetSuppliers, while sale entry calls GetCustomers.
            filters = accounts.Where(a => a.type >= 4), customers = accounts.Where(a => a.type is 3 or 5), banks = accounts.Where(a => a.type <= 2),
            currencies = await db.Currencies.Where(c => c.IsActive).OrderByDescending(c => c.IsMainCurrency)
                .ThenBy(c => c.ID).Select(c => new { c.ID, name = c.CurrencyName }).ToListAsync(),
            items = items.Select(i => new { i.ID, i.name, i.SKU, units = byItem[i.ID] }),
            warehouses = await db.WareHouses.Where(w => w.IsActive).OrderBy(w => w.ID)
                .Select(w => new { w.ID, w.Name }).ToListAsync()
        });
    }

    private Task<bool> Account(int id, bool bank) => db.Accounts.AnyAsync(a => a.ID == id && a.IsActive &&
        (bank ? a.AccountTypeID == 1 || a.AccountTypeID == 2 : a.AccountTypeID == 3 || a.AccountTypeID == 5));

    [HttpGet("balance")]
    public async Task<IActionResult> Balance(int account, int currency)
    {
        if (!(await access.For(User)).Contains("sales")) return Forbid();
        if (!await Account(account, false) && !await Account(account, true)) return Invalid();
        return Ok(new { balance = N(await db.AccountBalances.Where(b => b.AccountID == account && b.CurrencyID == currency)
            .OrderBy(b => b.ID).Select(b => b.Balance).FirstOrDefaultAsync()) });
    }

    [HttpGet]
    public async Task<IActionResult> List(int customer, int currency, DateOnly? start, DateOnly? end)
    {
        var rights = await access.For(User);
        if (!rights.Contains("sales")) return Forbid();
        if (start > end || end == DateOnly.MaxValue) return Invalid("historyDates");
        var query = Visible(rights);
        if (customer > 0) query = query.Where(x => x.AccountID == customer);
        if (currency > 0) query = query.Where(x => x.CurrencyID == currency);
        if (start.HasValue) query = query.Where(x => x.CreationDate >= Start(start.Value));
        if (end.HasValue) query = query.Where(x => x.CreationDate < Start(end.Value.AddDays(1)));
        return Ok(await query.OrderByDescending(p => p.CreationDate).ThenByDescending(p => p.ID).Select(p => new
        {
            p.ID, number = p.SaleNo, customer = p.AccountID, currency = p.CurrencyID,
            account = p.Account!.Name, currencyName = p.Currency!.CurrencyName, p.Remarks,
            date = DateTime.SpecifyKind(p.CreationDate, DateTimeKind.Utc),
            totalAmount = N(p.TotalAmount), paid = N(p.ReceivedAmount), remainingAmount = N(p.RemainingAmount),
            held = p.IsHolded, stock = p.CanAffectStock, refunded = p.IsRefunded,
            lineCount = db.SalesDetails.Count(d => d.SaleID == p.ID)
        }).ToListAsync());
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> Details(int id)
    {
        var rights = await access.For(User);
        if (!rights.Contains("sales")) return Forbid();
        if (!await Visible(rights).AnyAsync(p => p.ID == id)) return NotFound();
        return Ok(await db.SalesDetails.Where(d => d.SaleID == id).OrderBy(d => d.ID).Select(d => new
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
            balance = new AccountBalance { AccountID = account, CurrencyID = currency, CreatedByUserId = Actor, CreationDate = date };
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

    [HttpGet("price/{item:int}")]
    public async Task<IActionResult> Price(int item)
    {
        if (!(await access.For(User)).Contains("sales")) return Forbid();
        return Ok(new { price = N(await db.ItemsPrices.Where(x => x.ItemID == item)
            .OrderByDescending(x => x.CreationDate).ThenByDescending(x => x.ID)
            .Select(x => x.SalePrice).FirstOrDefaultAsync()) });
    }

    [HttpGet("availability")]
    public async Task<IActionResult> Availability(int item, int unit, int warehouse, decimal quantity)
    {
        if (!(await access.For(User)).Contains("sales")) return Forbid();
        var conversion = await db.UnitConversion.SingleOrDefaultAsync(x => x.ID == unit && x.ItemID == item);
        if (conversion == null || conversion.ExchangedAmount <= 0 || quantity < 0 ||
            !await db.WareHouses.AnyAsync(w => w.ID == warehouse && w.IsActive)) return Invalid("saleLineInvalid");
        var amounts = await db.StockBalances.Where(b => b.ItemID == item && b.WarehouseID == warehouse)
            .Select(b => b.Quantity).ToListAsync();
        try
        {
            // The row check requires one sufficient lot. Posting also checks the combined order.
            var required = quantity / conversion.ExchangedAmount;
            return Ok(new { available = N(amounts.Sum() * conversion.ExchangedAmount),
                sufficient = amounts.Any(q => q >= required) });
        }
        catch (ArithmeticException) { return Invalid(); }
    }

    [HttpGet("{id:int}/invoice")]
    public async Task<IActionResult> Invoice(int id)
    {
        var rights = await access.For(User);
        if (!rights.Contains("sales")) return Forbid();
        var sale = await Visible(rights).Include(s => s.Account).Include(s => s.Currency).SingleOrDefaultAsync(s => s.ID == id);
        if (sale == null) return NotFound();
        var original = $"فروش نمبر: {sale.SaleNo} | {sale.Remarks}";
        var prefix = $"فروش تغیر شمېره: {sale.ID} |";
        var entry = await db.JournalEntries.Where(e => e.AccountBalance!.AccountID == sale.AccountID &&
            e.AccountBalance.CurrencyID == sale.CurrencyID && e.Credit > 0 &&
            ((e.TransactionTypeID == 5 && e.Remarks == original) || (e.TransactionTypeID == 8 && e.Remarks!.StartsWith(prefix))))
            .OrderByDescending(e => e.ID).Select(e => new { e.Balance, e.Credit }).FirstOrDefaultAsync();
        decimal? previous = entry == null ? null : entry.Balance - entry.Credit;
        var settings = await db.Settings.Where(s => s.Key == "InvoiceLanguage" || s.Key == "InvoiceDate" ||
            s.Key == "SaleInvoicePrintPageType").ToDictionaryAsync(s => s.Key!, s => s.Value);
        var lines = await db.SalesDetails.Where(d => d.SaleID == id).OrderBy(d => d.ID)
            .Select(d => new { d.ItemID, item = d.Item!.NativeName, d.UnitConversion!.SubUnitID,
                unit = d.UnitConversion.SubUnit!.Name, d.Quantity, d.PerPrice, d.TotalPrice, d.Remarks }).ToListAsync();
        return Ok(new
        {
            company = await db.CompanyInformations.OrderBy(c => c.ID).Select(c =>
                new { c.Name, c.FirstPhone, c.SecondPhone, c.Address, c.Email }).FirstOrDefaultAsync(),
            settings, number = sale.SaleNo, date = TimeZoneInfo.ConvertTimeFromUtc(sale.CreationDate, Kabul).ToString("yyyy-MM-dd"),
            customer = sale.Account!.Name, sale.Account.Code, currency = sale.Currency!.CurrencyName,
            held = sale.IsHolded, refunded = sale.IsRefunded, sale.Remarks,
            totalAmount = N(sale.TotalAmount), receivedAmount = N(sale.ReceivedAmount),
            previousBalance = previous.HasValue ? N(previous.Value) : null,
            remainingAmount = N(sale.RemainingAmount + (sale.IsHolded || sale.IsRefunded ? 0 : previous ?? 0)),
            lines = lines.GroupBy(d => new { d.ItemID, d.item, d.SubUnitID, d.unit, d.PerPrice,
                remarks = string.IsNullOrWhiteSpace(d.Remarks) ? "" : d.Remarks }).Select(g => new
            {
                g.Key.item, g.Key.unit, g.Key.remarks, unitPrice = N(g.Key.PerPrice),
                quantity = N(g.Sum(d => d.Quantity)), totalAmount = N(g.Sum(d => d.TotalPrice))
            })
        });
    }

    private void Movement(StockBalance stock, SaleDetails detail, int type, DateTime date, string note)
    {
        db.StockTransactions.Add(new StockTransactions
        {
            StockBalance = stock, Quantity = detail.Quantity, TransactionID = type, UnitID = detail.UnitConversionID,
            CreatedByUserId = Actor, CreationDate = date, Remarks = note
        });
    }

    private async Task Reverse(Sales sale, DateTime date)
    {
        var original = $"فروش نمبر: {sale.SaleNo} | {sale.Remarks}";
        var prefix = $"فروش تغیر شمېره: {sale.ID} |";
        var entries = await db.JournalEntries.Include(e => e.AccountBalance).Where(e =>
            (e.TransactionTypeID == 5 && e.Remarks == original) ||
            (e.TransactionTypeID == 8 && e.Remarks!.StartsWith(prefix))).OrderBy(e => e.ID).ToListAsync();
        foreach (var entry in entries)
        {
            var balance = entry.AccountBalance!;
            balance.Balance += entry.Debit - entry.Credit;
            db.JournalEntries.Add(new JournalEntry
            {
                AccountBalance = balance, Balance = balance.Balance, Debit = entry.Credit, Credit = entry.Debit,
                CreatedByUserId = Actor, CreationDate = date, TransactionTypeID = 8, ChequePhoto = "",
                Remarks = $"فروش تغیر شمېره: {sale.ID} - عكس پخوانی ثبت"
            });
        }
    }

    public record Line(int Id, int Item, int Unit, int Warehouse,
        [property: System.Text.Json.Serialization.JsonRequired] decimal Quantity,
        [property: System.Text.Json.Serialization.JsonRequired] decimal UnitPrice,
        [property: System.Text.Json.Serialization.JsonRequired] decimal TotalAmount, string? Remarks);
    public record Input(int Id, int Number, DateOnly Date, int Customer, int Currency, int Bank, bool Held,
        bool Stock, decimal TotalAmount, decimal Paid, string? Remarks, List<Line> Lines);
    public record Settlement(int Bank, decimal Amount, string? Remarks);

    private void History(int number, string action) => db.UserHistories.Add(new UserHistory
    {
        CreationDate = DateTime.UtcNow, CreatedByUserId = Actor, ModelName = "sales", Details = $"{action} #{number}"
    });

    [HttpPost]
    public async Task<IActionResult> Save(Input input)
    {
        var rights = await access.For(User);
        if (!rights.Contains("sales")) return Forbid();
        await using var tx = await db.Database.BeginTransactionAsync();
        var edit = input.Id != 0;
        var p = edit ? await Visible(rights).SingleOrDefaultAsync(x => x.ID == input.Id) : new Sales();
        if (p == null) return NotFound();
        if (edit && (!p.IsHolded || p.IsRefunded)) return Invalid("saleLocked");
        if (input.Date == default || input.Number <= 0 || input.Lines.Count == 0 || input.Lines.Any(d => d == null)) return Invalid();
        if (await db.Sales.AnyAsync(x => x.ID != input.Id && x.SaleNo == input.Number)) return Invalid("saleDuplicate");
        if (!await Account(input.Customer, false) || !await db.Currencies.AnyAsync(c => c.ID == input.Currency && c.IsActive)
            || input.Bank != 0 && !await Account(input.Bank, true)) return Invalid();
        if (input.Paid < 0 || input.Paid > input.TotalAmount || input.Paid > 0 && input.Bank == 0)
            return Invalid("salePaymentInvalid");
        var old = await db.SalesDetails.Where(d => d.SaleID == input.Id).ToDictionaryAsync(d => d.ID);
        var now = DateTime.UtcNow;
        var date = input.Date == DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(now, Kabul)) ? now : Start(input.Date);
        try
        {
            if (input.TotalAmount != input.Lines.Sum(d => d.TotalAmount)) return Invalid("saleTotalInvalid");
            var unitIds = input.Lines.Select(d => d.Unit).Distinct().ToArray();
            var units = await db.UnitConversion.Where(u => unitIds.Contains(u.ID) && u.Item!.IsActive &&
                u.MainAmount > 0 && u.ExchangedAmount > 0).ToDictionaryAsync(u => u.ID);
            var warehouses = await db.WareHouses.Where(w => w.IsActive).Select(w => w.ID).ToListAsync();
            if (input.Lines.Any(d => d.Quantity <= 0 || d.UnitPrice < 0 || d.TotalAmount != d.Quantity * d.UnitPrice || !warehouses.Contains(d.Warehouse) ||
                !units.TryGetValue(d.Unit, out var unit) || unit.ItemID != d.Item)) return Invalid("saleLineInvalid");

            var submitted = new HashSet<int>();
            if (input.Lines.Any(d => d.Id != 0 && (!old.ContainsKey(d.Id) || !submitted.Add(d.Id))))
                return Invalid("saleLineInvalid");
            if (edit && p.CanAffectStock)
            {
                foreach (var detail in old.Values)
                {
                    var stock = await db.StockBalances.FindAsync(detail.StockItemId);
                    var unit = await db.UnitConversion.FindAsync(detail.UnitConversionID);
                    if (stock == null || unit == null || unit.ExchangedAmount == 0) return Invalid("saleStockMissing");
                    stock.Quantity += detail.Quantity / unit.ExchangedAmount;
                    Movement(stock, detail, 8, date, $"فروش نمبر: {p.SaleNo} تغیر پخوانی مقدار واپس سو | {detail.Remarks}");
                }
            }
            var itemIds = input.Lines.Select(d => d.Item).Distinct().ToArray();
            var warehouseIds = input.Lines.Select(d => d.Warehouse).Distinct().ToArray();
            var balances = await db.StockBalances.Where(b => itemIds.Contains(b.ItemID) && warehouseIds.Contains(b.WarehouseID))
                .OrderBy(b => b.CreationDate).ThenBy(b => b.ID).ToListAsync();
            var lots = balances.ToLookup(b => (b.ItemID, b.WarehouseID));
            var available = balances.ToDictionary(b => b.ID, b => b.Quantity);
            foreach (var group in input.Lines.GroupBy(d => (d.Item, d.Warehouse)))
            {
                var required = group.Sum(d => d.Quantity / units[d.Unit].ExchangedAmount);
                if (!lots.Contains(group.Key) || ((!edit || input.Stock) && lots[group.Key].Sum(b => b.Quantity) < required))
                    return Invalid("saleShortage");
            }
            if (edit)
            {
                await Reverse(p, date);
                db.SalesDetails.RemoveRange(old.Values);
            }
            p.AccountID = input.Customer;
            p.CurrencyID = input.Currency;
            p.SaleNo = input.Number;
            p.IsHolded = input.Held;
            p.CanAffectStock = input.Stock;
            p.CreationDate = date;
            p.CreatedByUserId = Actor;
            p.TotalAmount = input.TotalAmount;
            p.ReceivedAmount = input.Paid;
            p.RemainingAmount = input.TotalAmount - input.Paid;
            p.Remarks = input.Remarks ?? "";
            if (!edit) db.Sales.Add(p);
            await db.SaveChangesAsync();
            if (!p.IsHolded)
            {
                var note = edit ? $"فروش تغیر شمېره: {p.ID} | {p.Remarks}" : $"فروش نمبر: {p.SaleNo} | {p.Remarks}";
                var type = edit ? 8 : 5;
                await Post(p.AccountID, p.CurrencyID, 0, p.TotalAmount, type, note, date);
                if (p.ReceivedAmount > 0)
                {
                    await Post(p.AccountID, p.CurrencyID, p.ReceivedAmount, 0, type, note, date);
                    await Post(input.Bank, p.CurrencyID, 0, p.ReceivedAmount, type, note, date);
                }
            }
            foreach (var line in input.Lines)
            {
                var exchange = units[line.Unit].ExchangedAmount;
                var remaining = line.Quantity / exchange;
                foreach (var stock in lots[(line.Item, line.Warehouse)])
                {
                    if (remaining <= 0) break;
                    var take = Math.Min(available[stock.ID], remaining);
                    if (take <= 0) continue;
                    var quantity = take * exchange;
                    var detail = new SaleDetails
                    {
                        SaleID = p.ID, ItemID = line.Item, WarehouseID = line.Warehouse, StockItemId = stock.ID,
                        UnitConversionID = line.Unit, Quantity = quantity, PerPrice = line.UnitPrice,
                        TotalPrice = line.UnitPrice * quantity, Remarks = line.Remarks ?? "",
                        Profit = (line.UnitPrice - stock.PurchaseBaseCurrencyPrice * exchange) * quantity,
                        CreationDate = date, CreatedByUserId = Actor
                    };
                    db.SalesDetails.Add(detail);
                    available[stock.ID] -= take;
                    remaining -= take;
                    if (input.Stock)
                    {
                        stock.Quantity -= take;
                        Movement(stock, detail, edit ? 11 : 7, date,
                            edit ? $"فروش نمبر: {p.SaleNo} تغیر | {detail.Remarks}" : detail.Remarks);
                    }
                }
            }
            History(p.SaleNo, edit ? "تغییر" : "ثبت");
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
        if (!rights.Contains("sales")) return Forbid();
        await using var tx = await db.Database.BeginTransactionAsync();
        var sale = await Visible(rights).SingleOrDefaultAsync(p => p.ID == id);
        if (sale == null) return NotFound();
        if (!sale.IsHolded || sale.CanAffectStock || sale.IsRefunded) return Invalid("saleLocked");
        db.SalesDetails.RemoveRange(await db.SalesDetails.Where(d => d.SaleID == id).ToListAsync());
        db.Sales.Remove(sale);
        History(sale.SaleNo, "حذف");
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
        if (!rights.Contains("sales")) return Forbid();
        await using var tx = await db.Database.BeginTransactionAsync();
        var p = await Visible(rights).SingleOrDefaultAsync(x => x.ID == id);
        if (p == null) return NotFound();
        if (p.IsRefunded) return Invalid("saleLocked");
        var amount = input.Amount;
        if (amount < 0 || !refund && amount == 0 || amount > (refund ? p.ReceivedAmount : p.RemainingAmount)
            || amount > 0 && !await Account(input.Bank, true)) return Invalid("salePaymentInvalid");
        var now = DateTime.UtcNow;
        var note = $"فروش نمبر {p.SaleNo} {(refund ? "" : "رسید")}| {input.Remarks}";
        try
        {
            if (!refund)
            {
                p.ReceivedAmount += amount;
                p.RemainingAmount = p.TotalAmount - p.ReceivedAmount;
                await Post(input.Bank, p.CurrencyID, 0, amount, 5, note, now);
                await Post(p.AccountID, p.CurrencyID, amount, 0, 5, note, now);
            }
            else
            {
                // Held returns only affect stock. The reference leaves their refund status unchanged.
                if (!p.IsHolded)
                {
                    await Post(p.AccountID, p.CurrencyID, p.TotalAmount, 0, 9, note, now);
                    if (amount > 0)
                    {
                        await Post(p.AccountID, p.CurrencyID, 0, amount, 9, note, now);
                        await Post(input.Bank, p.CurrencyID, amount, 0, 9, note, now);
                    }
                    p.RemainingAmount = p.TotalAmount - p.ReceivedAmount;
                    p.IsRefunded = true;
                }
                if (p.CanAffectStock)
                {
                    var lines = await db.SalesDetails.Where(d => d.SaleID == id).OrderBy(d => d.ID).ToListAsync();
                    foreach (var detail in lines)
                    {
                        // Returns go to the first matching balance, unlike edit reversals.
                        var stock = await db.StockBalances.OrderBy(b => b.ID).FirstOrDefaultAsync(b =>
                            b.ItemID == detail.ItemID && b.WarehouseID == detail.WarehouseID);
                        var unit = await db.UnitConversion.FindAsync(detail.UnitConversionID);
                        if (stock == null || unit == null || unit.ExchangedAmount == 0) return Invalid("saleStockMissing");
                        stock.Quantity += detail.Quantity / unit.ExchangedAmount;
                        Movement(stock, detail, 8, now, note);
                    }
                }
            }
            await db.SaveChangesAsync();
            await tx.CommitAsync();
            return NoContent();
        }
        catch (ArithmeticException) { return Invalid(); }
    }
}
