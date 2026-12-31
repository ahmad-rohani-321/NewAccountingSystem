using NewAccountingSystem.Server.Data;
using NewAccountingSystem.Server.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Globalization;

namespace NewAccountingSystem.Server.Controllers
{
    [Authorize, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [Route("api/[controller]")]
    [ApiController]
    public partial class ReportsController(ApplicationDbContext context, PanelAccess access) : ControllerBase
    {
        private readonly ApplicationDbContext _context = context;

        // Database timestamps are UTC. Periods, snapshots and chart buckets use Kabul civil time.
        private static DateTime Local(DateTime value) => DateTime.SpecifyKind(value.AddMinutes(270), DateTimeKind.Unspecified);
        private static DateTime Utc(DateTime value) => value.AddMinutes(-270);
        private static DateTime? Utc(DateTime? value) => value.HasValue ? Utc(value.Value) : null;
        private async Task<bool> Allowed(string name) => (await access.For(User)).Contains(name);

        [HttpGet("GetAccountBalancesDashboard")]
        public async Task<ActionResult> GetAccountBalancesDashboard(string? accountTypeId = null, string? accountId = null)
        {
            if (!await Allowed("AccountBalancesDashboard")) return Forbid();
            int[] accountTypeIds = User.IsInRole(nameof(UserType.SuperAdmin)) || User.IsInRole(nameof(UserType.Admin))
                ? [1, 2, 3, 4, 5, 8, 9, 10, 12, 13] : [1, 2, 3, 4, 5, 9, 10, 12, 13];
            var selectedAccountTypeId = 0;
            var selectedAccountId = 0;
            if ((!string.IsNullOrWhiteSpace(accountTypeId) && !int.TryParse(accountTypeId, out selectedAccountTypeId)) ||
                (!string.IsNullOrWhiteSpace(accountId) && !int.TryParse(accountId, out selectedAccountId)) ||
                selectedAccountTypeId < 0 || (selectedAccountTypeId != 0 && !accountTypeIds.Contains(selectedAccountTypeId)) || selectedAccountId < 0)
            {
                return BadRequest("invalid");
            }

            var accountTypes = await _context.AccountTypes.AsNoTracking()
                .Where(x => accountTypeIds.Contains(x.ID))
                .OrderBy(x => x.ID)
                .Select(x => new { x.ID, x.Name }).ToListAsync();
            var currencies = await _context.Currencies.AsNoTracking()
                .OrderByDescending(x => x.IsMainCurrency).ThenBy(x => x.ID)
                .Select(x => new { x.ID, x.CurrencyName, x.CurrencySymbole }).ToListAsync();
            var accountOptions = await _context.Accounts.AsNoTracking()
                .Where(x => x.IsActive && accountTypeIds.Contains(x.AccountTypeID))
                .OrderBy(x => x.Code).ThenBy(x => x.ID)
                .Select(x => new { x.ID, x.Name, x.Code, x.AccountTypeID }).ToListAsync();

            if (selectedAccountId != 0 && !accountOptions.Any(x => x.ID == selectedAccountId))
            {
                return BadRequest("invalid");
            }

            var accounts = await _context.Accounts.AsNoTracking()
                .Where(x => x.IsActive && accountTypeIds.Contains(x.AccountTypeID) &&
                    (selectedAccountTypeId == 0 || x.AccountTypeID == selectedAccountTypeId) &&
                    (selectedAccountId == 0 || x.ID == selectedAccountId))
                .OrderBy(x => x.Code).ThenBy(x => x.ID)
                .Select(x => new { x.ID, x.Name, x.Code, x.AccountTypeID, AccountTypeName = x.AccountType!.Name })
                .ToListAsync();
            var selectedAccountIds = accounts.Select(x => x.ID).ToArray();
            var selectedCurrencyIds = currencies.Select(x => x.ID).ToArray();
            var savedBalances = await _context.AccountBalances.AsNoTracking()
                .Where(x => selectedAccountIds.Contains(x.AccountID) && selectedCurrencyIds.Contains(x.CurrencyID))
                .Select(x => new { x.AccountID, x.CurrencyID, x.Balance }).ToListAsync();
            var balanceLookup = savedBalances.GroupBy(x => (x.AccountID, x.CurrencyID))
                .ToDictionary(x => x.Key, x => x.Sum(b => b.Balance));

            var rows = accounts.SelectMany(account => currencies.Select(currency => new
                {
                    AccountId = account.ID,
                    AccountName = account.Name,
                    account.Code,
                    account.AccountTypeID,
                    account.AccountTypeName,
                    CurrencyId = currency.ID,
                    currency.CurrencyName,
                    currency.CurrencySymbole,
                    Balance = balanceLookup.GetValueOrDefault((account.ID, currency.ID))
                })).ToList();

            return Ok(new
            {
                Currencies = currencies,
                AccountTypes = accountTypes,
                Accounts = accountOptions,
                Rows = rows
            });
        }

        [HttpGet("GetSalesDashboard")]
        public async Task<ActionResult> GetSalesDashboard(string period = "month", DateTime? startDate = null, DateTime? endDate = null, int? accountId = null, int? currencyId = null)
        {
            if (!await Allowed("SalesDashboard")) return Forbid();
            if (!TryGetDateRange(period, startDate, endDate, out var start, out var end))
            {
                return BadRequest("historyDates");
            }

            var sales = await _context.Sales.AsNoTracking()
                .Where(x => (!accountId.HasValue || x.AccountID == accountId) && (!currencyId.HasValue || x.CurrencyID == currencyId) &&
                    x.CreationDate >= Utc(start) && x.CreationDate < Utc(end))
                .Select(x => new
                {
                    x.ID, x.SaleNo, CreationDate = Local(x.CreationDate), x.TotalAmount, x.ReceivedAmount,
                    x.RemainingAmount, x.IsHolded, x.IsRefunded, x.CanAffectStock,
                    x.CurrencyID, CurrencyName = x.Currency!.CurrencyName,
                    CustomerName = x.Account!.Name,
                    SellerName = x.CreatedByUser.FirstName + " " + x.CreatedByUser.LastName
                }).ToListAsync();

            var completed = sales.Where(x => !x.IsHolded && !x.IsRefunded).ToList();
            var saleIds = completed.Select(x => x.ID).ToArray();
            var details = await _context.SalesDetails.AsNoTracking()
                .Where(x => saleIds.Contains(x.SaleID))
                .Select(x => new
                {
                    x.SaleID, x.ItemID, ItemName = x.Item!.NativeName,
                    x.Quantity, x.Profit, x.UnitConversion!.ExchangedAmount
                }).ToListAsync();
            var profitBySale = details.GroupBy(x => x.SaleID)
                .ToDictionary(x => x.Key, x => x.Sum(d => d.Profit));

            var journal = await _context.JournalEntries.AsNoTracking()
                .Where(x => (x.TransactionTypeID == 5 || x.TransactionTypeID == 8 || x.TransactionTypeID == 9) &&
                    (!accountId.HasValue || x.AccountID == accountId || x.ReferencedAccountId == accountId) &&
                    (!currencyId.HasValue || x.CurrencyID == currencyId) &&
                    x.CreationDate >= Utc(start) && x.CreationDate < Utc(end))
                .Select(x => new
                {
                    x.TransactionTypeID, x.Debit, x.Credit,
                    CurrencyName = x.Currency!.CurrencyName
                }).ToListAsync();

            var currencySummary = completed.GroupBy(x => new { x.CurrencyID, x.CurrencyName })
                .Select(x => new
                {
                    x.Key.CurrencyID, x.Key.CurrencyName,
                    SalesCount = x.Count(),
                    TotalAmount = x.Sum(s => s.TotalAmount),
                    ReceivedAmount = x.Sum(s => s.ReceivedAmount),
                    RemainingAmount = x.Sum(s => s.RemainingAmount),
                    Profit = x.Sum(s => profitBySale.GetValueOrDefault(s.ID))
                }).OrderBy(x => x.CurrencyName).ToList();

            var topItems = details.Where(x => x.ExchangedAmount > 0)
                .GroupBy(x => new { x.ItemID, x.ItemName })
                .Select(x => new { x.Key.ItemID, x.Key.ItemName, Quantity = x.Sum(d => d.Quantity / d.ExchangedAmount), SalesCount = x.Select(d => d.SaleID).Distinct().Count() })
                .OrderByDescending(x => x.Quantity).Take(10).ToList();

            var topCustomers = completed.GroupBy(x => x.CustomerName)
                .Select(x => new { CustomerName = x.Key, SalesCount = x.Count() })
                .OrderByDescending(x => x.SalesCount).Take(10).ToList();

            var topSellers = completed.GroupBy(x => x.SellerName)
                .Select(x => new { SellerName = x.Key, SalesCount = x.Count() })
                .OrderByDescending(x => x.SalesCount).Take(10).ToList();

            var monthly = (end - start).TotalDays > 62;
            var calendar = new PersianCalendar();
            var chart = completed.GroupBy(x => monthly ? x.CreationDate.Date.AddDays(1 - calendar.GetDayOfMonth(x.CreationDate)) : x.CreationDate.Date)
                .Select(x => new { Date = x.Key, SalesCount = x.Count() })
                .OrderBy(x => x.Date).ToList();

            var journalActivity = journal.GroupBy(x => new { x.TransactionTypeID, x.CurrencyName })
                .Select(x => new
                {
                    x.Key.TransactionTypeID, x.Key.CurrencyName,
                    EntryCount = x.Count(), Debit = x.Sum(j => j.Debit), Credit = x.Sum(j => j.Credit)
                }).OrderBy(x => x.TransactionTypeID).ThenBy(x => x.CurrencyName).ToList();

            return Ok(new
            {
                Accounts = await _context.Sales.Select(x => new { id = x.AccountID, name = x.Account!.Code + " · " + x.Account.Name }).Distinct().OrderBy(x => x.name).ToListAsync(),
                Currencies = await _context.Currencies.Select(c => new { c.ID, name = c.CurrencyName }).ToListAsync(),
                StartDate = start, EndDate = end.AddDays(-1),
                CompletedCount = completed.Count,
                HoldCount = sales.Count(x => x.IsHolded && !x.IsRefunded),
                RefundedCount = sales.Count(x => x.IsRefunded),
                StockAffectedCount = completed.Count(x => x.CanAffectStock),
                CurrencySummary = currencySummary,
                Chart = chart,
                TopItems = topItems,
                TopCustomers = topCustomers,
                TopSellers = topSellers,
                JournalActivity = journalActivity,
                RecentSales = sales.OrderByDescending(x => x.CreationDate).ThenByDescending(x => x.ID).Take(15)
                    .Select(x => new { x.SaleNo, x.CreationDate, x.CustomerName, x.CurrencyName, x.TotalAmount,
                        Profit = !x.IsHolded && !x.IsRefunded ? (decimal?)profitBySale.GetValueOrDefault(x.ID) : null,
                        x.IsHolded, x.IsRefunded })
            });
        }

        [HttpGet("GetPurchasesDashboard")]
        public async Task<ActionResult> GetPurchasesDashboard(string period = "month", DateTime? startDate = null, DateTime? endDate = null, int? accountId = null, int? currencyId = null)
        {
            if (!await Allowed("PurchasesDashboard")) return Forbid();
            if (!TryGetDateRange(period, startDate, endDate, out var start, out var end))
            {
                return BadRequest("historyDates");
            }

            var purchases = await _context.Purchases.AsNoTracking()
                .Where(x => (!accountId.HasValue || x.AccountID == accountId) && (!currencyId.HasValue || x.CurrencyID == currencyId) &&
                    x.CreationDate >= Utc(start) && x.CreationDate < Utc(end))
                .Select(x => new
                {
                    x.ID, x.PurchaseNo, CreationDate = Local(x.CreationDate), x.TotalAmount, x.ReceivedAmount,
                    x.RemainingAmount, x.IsHolded, x.IsRefunded, x.CanAffectStock,
                    x.CurrencyID, CurrencyName = x.Currency!.CurrencyName,
                    SupplierName = x.Account!.Name,
                    PurchaserName = x.CreatedByUser.FirstName + " " + x.CreatedByUser.LastName
                }).ToListAsync();

            var completed = purchases.Where(x => !x.IsHolded && !x.IsRefunded).ToList();
            var purchaseIds = completed.Select(x => x.ID).ToArray();
            var details = await _context.PurchaseDetails.AsNoTracking()
                .Where(x => purchaseIds.Contains(x.PurchaseID))
                .Select(x => new
                {
                    x.PurchaseID, x.ItemID, ItemName = x.Item!.NativeName,
                    x.Quantity, x.UnitConversion!.ExchangedAmount
                }).ToListAsync();

            var journal = await _context.JournalEntries.AsNoTracking()
                .Where(x => (x.TransactionTypeID == 6 || x.TransactionTypeID == 10) &&
                    (!accountId.HasValue || x.AccountID == accountId || x.ReferencedAccountId == accountId) &&
                    (!currencyId.HasValue || x.CurrencyID == currencyId) &&
                    x.CreationDate >= Utc(start) && x.CreationDate < Utc(end))
                .Select(x => new
                {
                    x.TransactionTypeID, x.Debit, x.Credit,
                    CurrencyName = x.Currency!.CurrencyName
                }).ToListAsync();

            var currencySummary = completed.GroupBy(x => new { x.CurrencyID, x.CurrencyName })
                .Select(x => new
                {
                    x.Key.CurrencyID, x.Key.CurrencyName,
                    PurchasesCount = x.Count(),
                    TotalAmount = x.Sum(p => p.TotalAmount),
                    PaidAmount = x.Sum(p => p.ReceivedAmount),
                    RemainingAmount = x.Sum(p => p.RemainingAmount)
                }).OrderBy(x => x.CurrencyName).ToList();

            var topItems = details.Where(x => x.ExchangedAmount > 0)
                .GroupBy(x => new { x.ItemID, x.ItemName })
                .Select(x => new
                {
                    x.Key.ItemID, x.Key.ItemName,
                    Quantity = x.Sum(d => d.Quantity / d.ExchangedAmount),
                    PurchasesCount = x.Select(d => d.PurchaseID).Distinct().Count()
                }).OrderByDescending(x => x.Quantity).Take(10).ToList();

            var topSuppliers = completed.GroupBy(x => x.SupplierName)
                .Select(x => new { SupplierName = x.Key, PurchasesCount = x.Count() })
                .OrderByDescending(x => x.PurchasesCount).Take(10).ToList();

            var topPurchasers = completed.GroupBy(x => x.PurchaserName)
                .Select(x => new { PurchaserName = x.Key, PurchasesCount = x.Count() })
                .OrderByDescending(x => x.PurchasesCount).Take(10).ToList();

            var monthly = (end - start).TotalDays > 62;
            var calendar = new PersianCalendar();
            var chart = completed.GroupBy(x => monthly ? x.CreationDate.Date.AddDays(1 - calendar.GetDayOfMonth(x.CreationDate)) : x.CreationDate.Date)
                .Select(x => new { Date = x.Key, PurchasesCount = x.Count() })
                .OrderBy(x => x.Date).ToList();

            var journalActivity = journal.GroupBy(x => new { x.TransactionTypeID, x.CurrencyName })
                .Select(x => new
                {
                    x.Key.TransactionTypeID, x.Key.CurrencyName,
                    EntryCount = x.Count(), Debit = x.Sum(j => j.Debit), Credit = x.Sum(j => j.Credit)
                }).OrderBy(x => x.TransactionTypeID).ThenBy(x => x.CurrencyName).ToList();

            return Ok(new
            {
                Accounts = await _context.Purchases.Select(x => new { id = x.AccountID, name = x.Account!.Code + " · " + x.Account.Name }).Distinct().OrderBy(x => x.name).ToListAsync(),
                Currencies = await _context.Currencies.Select(c => new { c.ID, name = c.CurrencyName }).ToListAsync(),
                StartDate = start, EndDate = end.AddDays(-1),
                CompletedCount = completed.Count,
                HoldCount = purchases.Count(x => x.IsHolded && !x.IsRefunded),
                RefundedCount = purchases.Count(x => x.IsRefunded),
                StockAffectedCount = completed.Count(x => x.CanAffectStock),
                CurrencySummary = currencySummary,
                Chart = chart,
                TopItems = topItems,
                TopSuppliers = topSuppliers,
                TopPurchasers = topPurchasers,
                JournalActivity = journalActivity,
                RecentPurchases = purchases.OrderByDescending(x => x.CreationDate).ThenByDescending(x => x.ID).Take(15)
                    .Select(x => new
                    {
                        x.PurchaseNo, x.CreationDate, x.SupplierName, x.CurrencyName,
                        x.TotalAmount, x.ReceivedAmount, x.RemainingAmount, x.IsHolded, x.IsRefunded
                    })
            });
        }

        private bool TryGetDateRange(string period, DateTime? startDate, DateTime? endDate, out DateTime start, out DateTime end)
        {
            var today = DateTime.UtcNow.AddMinutes(270).Date;
            var calendar = new PersianCalendar();
            start = today;
            end = today.AddDays(1);
            switch (period)
            {
                case "today": return true;
                case "week": start = today.AddDays(-(((int)today.DayOfWeek + 1) % 7)); return true;
                case "month": start = today.AddDays(1 - calendar.GetDayOfMonth(today)); return true;
                case "sixMonths": start = calendar.AddMonths(today, -6); return true;
                case "year": start = calendar.ToDateTime(calendar.GetYear(today), 1, 1, 0, 0, 0, 0); return true;
                case "custom":
                    if (!startDate.HasValue || !endDate.HasValue || startDate.Value.Date > endDate.Value.Date ||
                        endDate.Value.Date == DateTime.MaxValue.Date || startDate.Value.Date < calendar.MinSupportedDateTime.Date)
                        return false;
                    start = startDate.Value.Date;
                    end = endDate.Value.Date.AddDays(1);
                    return true;
                default: return false;
            }
        }
    }
}

