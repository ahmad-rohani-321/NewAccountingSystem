using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Globalization;

namespace NewAccountingSystem.Server.Controllers;

public partial class ReportsController
{
    [HttpGet("GetBalanceSheet")]
    public async Task<ActionResult> GetBalanceSheet(string period = "today", DateTime? startDate = null,
        DateTime? endDate = null, int? currencyId = null, CancellationToken cancellationToken = default, bool excel = false, string lang = "en")
    {
        if (!await Allowed("BalanceSheet")) return Forbid();
        string L(string en, string ps, string fa) => lang switch { "ps" => ps, "fa" => fa, _ => en };
        string? AccountGroup(int id, string? fallback) => id switch
        {
            1 => L("Cash", "تجرۍ", "صندوق"),
            2 => L("Bank", "بانک", "بانک"),
            3 => L("Customer", "پېرودونکی", "مشتری"),
            4 => L("Supplier", "عرضه کوونکی", "عرضه‌کننده"),
            5 => L("Customer and supplier", "معامله کوونکی", "مشتری و عرضه‌کننده"),
            8 => L("Shareholder", "شریک", "شریک"),
            9 => L("Employee", "کارمند", "کارمند"),
            10 => L("Walk-in", "عادي", "عادی"),
            _ => fallback
        };
        var today = DateTime.UtcNow.AddMinutes(270).Date;
        var calendar = new PersianCalendar();
        var month = today.AddDays(1 - calendar.GetDayOfMonth(today));
        var week = today.AddDays(-((int)today.DayOfWeek + 1) % 7);
        var year = calendar.ToDateTime(calendar.GetYear(today), 1, 1, 0, 0, 0, 0);
        var (from, to) = period switch
        {
            "today" => (today, today),
            "week" => (week, week.AddDays(6)),
            "month" => (month, calendar.AddMonths(month, 1).AddDays(-1)),
            "year" => (year, calendar.AddYears(year, 1).AddDays(-1)),
            "sixMonths" => (calendar.AddMonths(today, -6), today),
            "date" when endDate.HasValue => (endDate.Value.Date, endDate.Value.Date),
            "custom" when startDate.HasValue && endDate.HasValue => (startDate.Value.Date, endDate.Value.Date),
            _ => (DateTime.MinValue, DateTime.MinValue)
        };
        if (from < new DateTime(1900, 1, 1) || to < from || to >= DateTime.MaxValue.Date)
            return BadRequest("historyDates");

        await using var transaction = await _context.Database.BeginTransactionAsync(cancellationToken);
        var currencies = await _context.Currencies.AsNoTracking().OrderByDescending(x => x.IsMainCurrency)
            .ThenBy(x => x.ID).Select(x => new { x.ID, x.CurrencyName, x.IsActive, x.IsMainCurrency })
            .ToListAsync(cancellationToken);
        var main = currencies.FirstOrDefault(x => x.IsMainCurrency && x.IsActive);
        var currency = currencyId.HasValue ? currencies.FirstOrDefault(x => x.ID == currencyId && x.IsActive) : main;
        if (main == null || currency == null) return BadRequest("reportCurrency");

        // The opening snapshot is the close of the day before the period starts.
        DateTime? openingDate = period is "today" or "date" ? null : from.AddDays(-1);
        var end = Utc(to.AddDays(1));
        var firstCutoff = Utc((openingDate ?? to).AddDays(1));
        var rates = (await _context.CurrencyExchanges.AsNoTracking()
            .Where(x => x.MainCurrencyID == main.ID && x.CreationDate < end)
            .OrderByDescending(x => x.CreationDate).ThenByDescending(x => x.ID)
            .Select(x => new { x.SubCurrencyID, x.CreationDate, x.CurrencyExchangeRate })
            .ToListAsync(cancellationToken)).ToLookup(x => x.SubCurrencyID);
        if (currency.ID != main.ID && new[] { end, firstCutoff }.Any(cutoff =>
                (rates[currency.ID].FirstOrDefault(x => x.CreationDate < cutoff)?.CurrencyExchangeRate ?? 0) <= 0))
            return BadRequest("reportNoRate");

        var journal = await _context.JournalEntries.AsNoTracking().Where(x => x.CreationDate < end)
            .Select(x => new
            {
                x.CreationDate, x.Credit, x.Debit, x.TransactionTypeID, x.AccountBalance!.CurrencyID,
                // Opening entries can store a negative amount in Debit. Their signed Balance is authoritative.
                Movement = x.TransactionTypeID == 1 ? x.Balance : x.Credit - x.Debit,
                x.AccountBalance!.AccountID, x.AccountBalance!.Account!.Code, x.AccountBalance!.Account!.Name,
                x.AccountBalance!.Account!.AccountTypeID, Group = x.AccountBalance!.Account!.AccountType!.Name
            }).ToListAsync(cancellationToken);
        var profits = await _context.SalesDetails.AsNoTracking()
            .Where(x => !x.Sale!.IsHolded && !x.Sale!.IsRefunded && x.Sale!.CreationDate < end)
            .Select(x => new { x.Profit, x.Sale!.CurrencyID, x.Sale!.CreationDate }).ToListAsync(cancellationToken);
        var stock = await _context.StockBalances.AsNoTracking()
            .Select(x => new { x.ID, x.ItemID, x.WarehouseID, Name = x.Item!.NativeName, Warehouse = x.Warehouse!.Name,
                x.Quantity, x.PurchaseBaseCurrencyPrice }).ToListAsync(cancellationToken);
        var movements = (await _context.StockTransactions.AsNoTracking().Where(x => x.CreationDate >= firstCutoff)
            .Select(x => new { x.StockBalanceID, x.CreationDate, x.TransactionID, x.Quantity, x.Unit!.ExchangedAmount })
            .ToListAsync(cancellationToken)).ToLookup(x => x.StockBalanceID);
        var costs = (await _context.PurchaseDetails.AsNoTracking()
            .Where(x => !x.Purchase!.IsHolded && !x.Purchase!.IsRefunded)
            .OrderByDescending(x => x.Purchase!.CreationDate).ThenByDescending(x => x.ID)
            .Select(x => new { x.ItemID, x.WarehouseID, x.PerPrice, x.UnitConversion!.MainAmount,
                x.Purchase!.CurrencyID, x.Purchase!.CreationDate })
            .ToListAsync(cancellationToken)).ToLookup(x => (x.ItemID, x.WarehouseID));
        await transaction.CommitAsync(cancellationToken);

        BalanceSheetSnapshot Snapshot(DateTime date)
        {
            var cutoff = Utc(date.AddDays(1));
            var rows = new List<BalanceSheetLine>();
            var warnings = new List<string>();
            var missingRates = new HashSet<int>();
            var rateCache = new Dictionary<(int, DateTime), decimal>();

            decimal Rate(int id, DateTime before)
            {
                if (id == main.ID) return 1;
                if (!rateCache.TryGetValue((id, before), out var rate))
                {
                    rate = rates[id].FirstOrDefault(x => x.CreationDate < before)?.CurrencyExchangeRate ?? 0;
                    rateCache[(id, before)] = rate;
                }
                if (rate <= 0) missingRates.Add(id);
                return rate;
            }

            decimal ToMain(decimal amount, int id, DateTime before)
            {
                if (amount == 0) return 0;
                var rate = Rate(id, before);
                return rate > 0 ? amount / rate : 0;
            }

            var displayRate = Rate(currency.ID, cutoff);
            void Add(string section, string? group, string? name, string? code, decimal amount)
            {
                var value = Math.Round(amount * displayRate, 3, MidpointRounding.AwayFromZero);
                if (value != 0) rows.Add(new(section, group ?? "", name ?? "", code ?? "", value));
            }

            var entries = journal.Where(x => x.CreationDate < cutoff).ToList();
            decimal exchangeAdjustment = 0;
            foreach (var account in entries.GroupBy(x => new { x.AccountID, x.AccountTypeID, x.Name, x.Code, x.Group }))
            {
                var key = account.Key;
                if (key.AccountTypeID == 8)
                {
                    // Share contributions and allocations already appear in the journal.
                    Add("equity", AccountGroup(key.AccountTypeID, key.Group), key.Name, key.Code, account.Sum(x =>
                        ToMain(-x.Movement, x.CurrencyID, x.CreationDate.AddTicks(1))));
                }
                else if (key.AccountTypeID is 1 or 2 or 3 or 4 or 5 or 9 or 10)
                {
                    var balances = account.GroupBy(x => x.CurrencyID)
                        .Select(postings =>
                        {
                            var closingBalance = ToMain(postings.Sum(x => x.Movement), postings.Key, cutoff);
                            if (postings.Key != main.ID && Rate(postings.Key, cutoff) > 0 &&
                                postings.Where(x => x.Movement != 0).All(x => Rate(postings.Key, x.CreationDate.AddTicks(1)) > 0))
                            {
                                var bookedBalance = postings.Sum(x =>
                                    ToMain(x.Movement, postings.Key, x.CreationDate.AddTicks(1)));
                                exchangeAdjustment += closingBalance - bookedBalance;
                            }
                            return closingBalance;
                        }).ToList();
                    Add("assets", AccountGroup(key.AccountTypeID, key.Group), key.Name, key.Code, balances.Where(x => x > 0).Sum());
                    Add("liabilities", AccountGroup(key.AccountTypeID, key.Group), key.Name, key.Code, -balances.Where(x => x < 0).Sum());
                }
                else if (key.AccountTypeID is not (6 or 7 or 11) && account.Any(x => x.Credit != x.Debit))
                {
                    warnings.Add(L("Unknown account type", "د حساب ډول نه دی پېژندل شوی", "نوع حساب ناشناخته") + $" {key.Code} {key.Name}");
                }
            }

            var earnings = L("Retained earnings", "ساتل شوې ګټه", "سود انباشته");
            Add("equity", earnings, L("Exchange revaluation", "د اسعارو د ارزښت بدلون", "تغییر ارزش اسعار"), "", exchangeAdjustment);
            Add("equity", earnings, L("Gross sales profit", "د فروش ناخالصه ګټه", "سود ناخالص فروش"), "", profits.Where(x => x.CreationDate < cutoff)
                .Sum(x => ToMain(x.Profit, x.CurrencyID, x.CreationDate.AddTicks(1))));
            foreach (var account in entries.Where(x => x.AccountTypeID is 6 or 7 or 11)
                         .GroupBy(x => new { x.Code, x.Name, x.AccountTypeID }))
            {
                // Nominal income and expense accounts receive a second same-account offset posting.
                Add("equity", earnings, account.Key.Name, account.Key.Code, account.Sum(x => ToMain(
                    account.Key.AccountTypeID == 6 ? x.Debit : account.Key.AccountTypeID == 7 ? -x.Credit : x.Debit - x.Credit,
                    x.CurrencyID, x.CreationDate.AddTicks(1))));
            }
            Add("equity", earnings, L("Salaries paid", "ورکړل شوي معاشونه", "معاشات پرداخت شده"), "", entries.Where(x => x.TransactionTypeID == 15 &&
                x.AccountTypeID is 1 or 2).Sum(x => ToMain(x.Credit - x.Debit, x.CurrencyID, x.CreationDate.AddTicks(1))));
            Add("equity", earnings, L("Distributed earnings", "وېشل شوې ګټه", "سود توزیع شده"), "", entries.Where(x => x.AccountTypeID == 8 && x.TransactionTypeID == 16)
                .Sum(x => ToMain(x.Credit - x.Debit, x.CurrencyID, x.CreationDate.AddTicks(1))));

            var missingCosts = false;
            var invalidStock = false;
            foreach (var item in stock.GroupBy(x => new { x.ItemID, x.WarehouseID, x.Name, x.Warehouse }))
            {
                var quantities = item.Select(x => new
                {
                    Stock = x,
                    Quantity = x.Quantity - movements[x.ID].Where(m => m.CreationDate >= cutoff).Sum(m =>
                    {
                        if (m.ExchangedAmount <= 0 || m.TransactionID is < 1 or > 13)
                        {
                            invalidStock = true;
                            return 0;
                        }
                        var direction = m.TransactionID is 1 or 2 or 5 or 6 or 8 or 12 ? 1 : -1;
                        return direction * Math.Round(m.Quantity / m.ExchangedAmount, 3);
                    })
                }).ToList();
                var quantity = quantities.Sum(x => x.Quantity);
                if (quantity == 0) continue;
                if (quantity < 0) invalidStock = true;
                var prices = costs[(item.Key.ItemID, item.Key.WarehouseID)];
                var cost = prices.FirstOrDefault(x => x.CreationDate < cutoff);
                decimal value;
                if (cost != null && cost.MainAmount > 0 && cost.PerPrice > 0)
                {
                    value = ToMain(quantity * cost.PerPrice / cost.MainAmount, cost.CurrencyID, cost.CreationDate.AddTicks(1));
                }
                else if (!prices.Any())
                {
                    if (quantities.Any(x => x.Quantity != 0 && x.Stock.PurchaseBaseCurrencyPrice <= 0)) missingCosts = true;
                    value = quantities.Sum(x => x.Quantity * x.Stock.PurchaseBaseCurrencyPrice);
                }
                else
                {
                    missingCosts = true;
                    continue;
                }
                Add("assets", L("Inventory", "د ګدام موجودي", "موجودی گدام"), $"{item.Key.Name} · {item.Key.Warehouse}", "", value);
            }

            if (stock.Count > 0) warnings.Add(L("Stock is estimated from recorded prices. Historical costs are incomplete.", "موجودي د ثبت شوو بیو پر بنسټ اټکل شوې؛ د تاریخي لګښت بشپړ ثبت نشته.", "ارزش موجودی از قیمت‌های ثبت شده تخمین شده است. هزینه‌های تاریخی کامل نیست."));
            if (invalidStock) warnings.Add(L("Invalid quantity or unit conversion in stock history.", "د ګدام په تاریخ کې نامعتبر مقدار یا د واحد بدلون شته.", "مقدار یا تبدیل واحد در تاریخچه گدام نامعتبر است."));
            if (missingCosts) warnings.Add(L("Some items lack prices and are excluded.", "د بیې له نشتوالي د ځینو توکو ارزښت په مجموعه کې نه دی شامل.", "برخی اجناس به دلیل نداشتن قیمت از مجموع حذف شده‌اند."));
            if (missingRates.Count > 0)
                warnings.Add(L("Missing exchange rates. Excluded currencies ", "د تبادلې نرخ نشته؛ اړوند ارزښتونه نه دي شامل: ", "نرخ تبادله موجود نیست. اسعار حذف شده ") +
                    string.Join(L(", ", "، ", "، "), currencies.Where(x => missingRates.Contains(x.ID)).Select(x => x.CurrencyName)));
            if (date < today || profits.Count > 0)
                warnings.Add(L("Edits and returns can affect historical profit.", "د پخوانیو فروشونو تغیر او واپسي د تاریخي ګټې پر بشپړتیا اغېز کولی شي.", "تغییر و برگشت فروش ممکن است بر سود تاریخی تأثیر بگذارد."));

            return new(date, rows.OrderBy(x => x.Section).ThenBy(x => x.Group)
                .ThenBy(x => x.Code).ThenBy(x => x.Name).ToList(), warnings);
        }

        var closing = Snapshot(to);
        var opening = openingDate.HasValue ? Snapshot(openingDate.Value) : null;
        if (excel)
        {
            return File(BalanceSheetWorkbook.Create(currency.CurrencyName ?? "", opening, closing, lang),
                "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", $"balance-sheet-{to:yyyy-MM-dd}.xlsx");
        }

        return Ok(new
        {
            Currency = currency,
            Currencies = currencies.Where(x => x.IsActive),
            From = from,
            Closing = closing,
            Opening = opening
        });
    }
}

