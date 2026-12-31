using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace NewAccountingSystem.Server.Controllers
{
    public partial class ReportsController
    {
        [HttpGet("GetOperationalReport/activity")]
        public async Task<ActionResult> GetActivityReport(string period = "all", DateTime? startDate = null,
            DateTime? endDate = null, string? search = null, CancellationToken ct = default)
        {
            var grants = await access.For(User);
            if (!grants.Contains("activity")) return Forbid();
            var actor = User.FindFirstValue(ClaimTypes.NameIdentifier);
            var query = _context.UserHistories.AsNoTracking();
            if (!grants.Contains("allRecords")) query = query.Where(x => x.CreatedByUserId == actor);
            DateTime? from = null, to = null;
            if (period != "all")
            {
                if (!TryGetDateRange(period, startDate, endDate, out var start, out var end))
                    return BadRequest("historyDates");
                from = start;
                to = end.AddDays(-1);
                query = query.Where(x => x.CreationDate >= Utc(start) && x.CreationDate < Utc(end));
            }
            var term = search?.Trim().ToLowerInvariant() ?? "";
            if (term.Length > 120) return BadRequest("invalid");
            if (term.Length > 0) query = query.Where(x =>
                (x.CreatedByUser.UserName + " " + x.ModelName + " " + x.Details).ToLower().Contains(term));
            var rows = await query.OrderByDescending(x => x.ID)
                .Select(x => new { x.CreationDate, x.CreatedByUser.UserName, x.ModelName, x.Details }).ToListAsync(ct);
            var table = new OperationalReportTableViewModel
            {
                Title = "activity", Columns = ["date", "userName", "action", "details"],
                Rows = rows.Select(x => new object?[] { Local(x.CreationDate), x.UserName, x.ModelName, x.Details }).ToList()
            };
            return Ok(new { StartDate = from, EndDate = to, Tables = new[] { table } });
        }

        [HttpGet("GetOperationalReportFilters/{report}")]
        public async Task<ActionResult> GetOperationalReportFilters(string report, CancellationToken cancellationToken)
        {
            if (report is not ("StockCard" or "WarehouseActivity" or "ItemTradeHistory" or "PaymentRegister" or "CreditTrades" or "AccountStatement") || !await Allowed(report)) return Forbid();
            var stock = report is "StockCard" or "WarehouseActivity" or "ItemTradeHistory";
            var trading = report is "CreditTrades" or "AccountStatement" or "ItemTradeHistory";
            var payments = report == "PaymentRegister";
            if (!stock && !trading && !payments)
            {
                return BadRequest("error");
            }

            var warehouses = stock ? await _context.WareHouses.AsNoTracking().OrderBy(x => x.Name)
                .Select(x => new { x.ID, x.Name }).ToListAsync(cancellationToken) : null;
            var items = stock ? await _context.Items.AsNoTracking().OrderBy(x => x.NativeName)
                .Select(x => new { x.ID, Name = x.NativeName, x.CategoryId }).ToListAsync(cancellationToken) : null;
            var categories = stock ? await _context.Categories.AsNoTracking().OrderBy(x => x.Name)
                .Select(x => new { x.ID, x.Name }).ToListAsync(cancellationToken) : null;
            var accounts = trading || payments ? await _context.Accounts.AsNoTracking()
                .Where(x => payments ? x.AccountTypeID == 1 || x.AccountTypeID == 2 : x.AccountTypeID == 3 ||
                    x.AccountTypeID == 4 || x.AccountTypeID == 5 || x.AccountTypeID == 10 ||
                    (report == "AccountStatement" && (x.AccountTypeID == 12 || x.AccountTypeID == 13)))
                .OrderBy(x => x.Code).ThenBy(x => x.Name)
                .Select(x => new { x.ID, Name = x.Code + " · " + x.Name }).ToListAsync(cancellationToken) : null;
            var currencies = trading || payments ? await _context.Currencies.AsNoTracking().OrderByDescending(x => x.IsMainCurrency)
                .ThenBy(x => x.CurrencyName).Select(x => new { x.ID, Name = x.CurrencyName }).ToListAsync(cancellationToken) : null;

            return Ok(new { Categories = categories, Warehouses = warehouses, Items = items, Accounts = accounts, Currencies = currencies });
        }

        [HttpGet("GetOperationalReport/{report}")]
        public async Task<ActionResult> GetOperationalReport(string report, string period = "month", DateTime? startDate = null,
            DateTime? endDate = null, int? warehouseId = null, int? itemId = null, int? accountId = null,
            int? currencyId = null, string documentType = "all", CancellationToken cancellationToken = default, int? categoryId = null)
        {
            if (report is not ("StockCard" or "WarehouseActivity" or "ItemTradeHistory" or "PaymentRegister" or "CreditTrades" or "AccountStatement") || !await Allowed(report)) return Forbid();
            var allOpenDocuments = report == "CreditTrades" && period == "all";
            var start = DateTime.MinValue;
            var end = DateTime.MaxValue;
            if (!allOpenDocuments && !TryGetDateRange(period, startDate, endDate, out start, out end))
            {
                return BadRequest("historyDates");
            }
            if (categoryId <= 0 || warehouseId <= 0 || itemId <= 0 || accountId <= 0 || currencyId <= 0 ||
                documentType is not ("all" or "sale" or "purchase"))
            {
                return BadRequest("invalid");
            }
            if ((report == "StockCard" && (!warehouseId.HasValue || !itemId.HasValue)) ||
                (report == "AccountStatement" && !accountId.HasValue))
            {
                return BadRequest("reportRequired");
            }

            var tables = new List<OperationalReportTableViewModel>();

            void AddTable(string title, string[] columns, IEnumerable<object?[]> rows)
            {
                tables.Add(new OperationalReportTableViewModel()
                {
                    Title = title,
                    Columns = columns,
                    Rows = rows.ToList()
                });
            }

            if (report is "StockCard" or "WarehouseActivity")
            {
                var movements = await _context.StockTransactions.AsNoTracking()
                    .Where(x => x.CreationDate < Utc(end) && (!itemId.HasValue || x.StockBalance!.ItemID == itemId) &&
                        (!categoryId.HasValue || x.StockBalance!.Item!.CategoryId == categoryId) &&
                        (!warehouseId.HasValue || x.StockBalance!.WarehouseID == warehouseId))
                    .OrderBy(x => x.CreationDate).ThenBy(x => x.ID)
                    .Select(x => new
                    {
                        CreationDate = Local(x.CreationDate), x.TransactionID, x.Quantity, x.Remarks,
                        x.StockBalance!.ItemID, x.StockBalance!.WarehouseID,
                        Item = x.StockBalance!.Item!.NativeName, Warehouse = x.StockBalance!.Warehouse!.Name,
                        BaseUnit = x.StockBalance!.Item!.Unit!.Name, Unit = x.Unit!.SubUnit!.Name,
                        Factor = x.Unit!.ExchangedAmount, Type = x.Transaction!.Name
                    }).ToListAsync(cancellationToken);
                if (movements.Any(x => x.Factor <= 0 || x.TransactionID is < 1 or > 13))
                {
                    return BadRequest("reportConversion");
                }

                var balances = await _context.StockBalances.AsNoTracking()
                    .Where(x => (!itemId.HasValue || x.ItemID == itemId) &&
                        (!categoryId.HasValue || x.Item!.CategoryId == categoryId) &&
                        (!warehouseId.HasValue || x.WarehouseID == warehouseId))
                    .Select(x => new { x.ItemID, x.WarehouseID, Item = x.Item!.NativeName,
                        Warehouse = x.Warehouse!.Name, BaseUnit = x.Item!.Unit!.Name })
                    .Distinct().ToListAsync(cancellationToken);
                var entries = movements.ToLookup(x => (x.ItemID, x.WarehouseID));
                var summary = new List<object?[]>();
                var history = new List<object?[]>();
                foreach (var balance in balances.OrderBy(x => x.Warehouse).ThenBy(x => x.Item))
                {
                    var quantity = entries[(balance.ItemID, balance.WarehouseID)].Select(x => new
                    {
                        Entry = x,
                        Quantity = Math.Round(x.Quantity / x.Factor, 3) *
                            (x.TransactionID is 1 or 2 or 5 or 6 or 8 or 12 ? 1 : -1)
                    }).ToList();
                    if (quantity.Count == 0 && report == "WarehouseActivity")
                    {
                        continue;
                    }

                    var opening = quantity.Where(x => x.Entry.CreationDate < start).Sum(x => x.Quantity);
                    var periodEntries = quantity.Where(x => x.Entry.CreationDate >= start).ToList();
                    var closing = opening + periodEntries.Sum(x => x.Quantity);
                    if (report == "StockCard")
                    {
                        summary.Add([balance.Warehouse, balance.Item, balance.BaseUnit, opening,
                            periodEntries.Where(x => x.Quantity > 0).Sum(x => x.Quantity),
                            -periodEntries.Where(x => x.Quantity < 0).Sum(x => x.Quantity), closing]);
                        var running = opening;
                        foreach (var entry in periodEntries)
                        {
                            running += entry.Quantity;
                            history.Add([entry.Entry.CreationDate, "movement" + entry.Entry.TransactionID, entry.Entry.Quantity, entry.Entry.Unit,
                                entry.Quantity, running, entry.Entry.Remarks]);
                        }
                    }
                    else
                    {
                        decimal Total(params int[] types) => periodEntries.Where(x => types.Contains(x.Entry.TransactionID)).Sum(x => x.Quantity);
                        summary.Add([balance.Warehouse, balance.Item, balance.BaseUnit, opening, Total(1, 2, 3),
                            Total(5), -Total(7), Total(12), -Total(4), Total(8), -Total(10), -Total(9), Total(6, 11, 13), closing]);
                    }
                }

                if (report == "StockCard")
                {
                    AddTable("stockSummary", ["warehouse", "item", "unit", "reportOpening", "inbound", "outbound", "reportClosing"], summary);
                    AddTable("movementHistory", ["date", "transactionType", "quantity", "purchaseUnit", "baseChange", "stockRemaining", "remarks"], history);
                }
                else
                {
                    AddTable("WarehouseActivity", ["warehouse", "item", "unit", "reportOpening", "otherMovements",
                        "entry6", "entry5", "movement12", "movement4", "entry9", "entry10", "movement9", "netAdjustments", "reportClosing"], summary);
                }
            }
            else if (report is "PaymentRegister" or "AccountStatement")
            {
                var payments = report == "PaymentRegister";
                var journal = await _context.JournalEntries.AsNoTracking()
                    .Where(x => x.CreationDate < Utc(end) && (!payments || x.CreationDate >= Utc(start)) &&
                        (!accountId.HasValue || x.AccountID == accountId) &&
                        (!currencyId.HasValue || x.CurrencyID == currencyId) &&
                        (payments ? x.Account!.AccountTypeID == 1 || x.Account!.AccountTypeID == 2 :
                            x.Account!.AccountTypeID == 3 || x.Account!.AccountTypeID == 4 ||
                            x.Account!.AccountTypeID == 5 || x.Account.AccountTypeID == 10 ||
                            x.Account.AccountTypeID == 12 || x.Account.AccountTypeID == 13))
                    .OrderBy(x => x.CreationDate).ThenBy(x => x.ID)
                    .Select(x => new
                    {
                        CreationDate = Local(x.CreationDate), x.TransactionTypeID, x.Credit, x.Debit, x.Balance, x.Remarks,
                        Movement = x.TransactionTypeID == 1 && x.Debit < 0 ? x.Balance : x.Credit - x.Debit,
                        x.CurrencyID, Currency = x.Currency!.CurrencyName ?? "",
                        Account = x.Account!.Name, Type = x.TransactionType!.TypeName
                    }).ToListAsync(cancellationToken);

                if (payments)
                {
                    var movements = journal.Where(x => x.TransactionTypeID != 1).ToList();
                    AddTable("currencyMovements", ["currency", "transactionType", "credit", "debit", "net"],
                        movements.GroupBy(x => new { x.CurrencyID, x.Currency, x.TransactionTypeID, x.Type })
                            .OrderBy(x => x.Key.Currency).ThenBy(x => x.Key.Type)
                            .Select(x => new object?[] { x.Key.Currency, "entry" + x.Key.TransactionTypeID, x.Sum(y => y.Credit), x.Sum(y => y.Debit),
                                x.Sum(y => y.Credit - y.Debit) }));
                    AddTable("cashMovements", ["date", "account", "currency", "transactionType", "credit", "debit", "remarks"],
                        movements.Select(x => new object?[] { x.CreationDate, x.Account, x.Currency, "entry" + x.TransactionTypeID, x.Credit, x.Debit, x.Remarks }));
                }
                else
                {
                    var summary = new List<object?[]>();
                    var history = new List<object?[]>();
                    foreach (var group in journal.GroupBy(x => new { x.CurrencyID, x.Currency }).OrderBy(x => x.Key.Currency))
                    {
                        var opening = group.Where(x => x.CreationDate < start).Sum(x => x.Movement);
                        var running = opening;
                        foreach (var entry in group.Where(x => x.CreationDate >= start))
                        {
                            running += entry.Movement;
                            history.Add([entry.CreationDate, entry.Account, entry.Currency, "entry" + entry.TransactionTypeID, entry.Credit, entry.Debit, running, entry.Remarks]);
                        }
                        summary.Add([group.Key.Currency, opening, running]);
                    }

                    AddTable("accountSummary", ["currency", "startBalance", "endBalance"], summary);
                    AddTable("accountMovements", ["date", "account", "currency", "transactionType", "credit", "debit", "balance", "remarks"], history);
                    var documents = await GetOpenDocuments(null, null, accountId, currencyId, "all", cancellationToken);
                    AddOpenDocumentTables(documents, AddTable);
                }
            }
            else if (report == "CreditTrades")
            {
                var documents = await GetOpenDocuments(allOpenDocuments ? null : start, allOpenDocuments ? null : end, accountId, currencyId, documentType, cancellationToken);
                AddOpenDocumentTables(documents, AddTable);
            }
            else if (report == "ItemTradeHistory")
            {
                var rows = await GetItemTrades(start, end, accountId, currencyId, itemId, warehouseId, categoryId, documentType, cancellationToken);
                AddTable("ItemTradeHistory", ["date", "transactionType", "number", "account", "item", "warehouse", "purchaseUnit", "quantity",
                    "baseQty", "unitPrice", "basePrice", "totalAmount", "profit", "currency", "purchaseStatus"],
                    rows.OrderByDescending(x => x.Date).ThenByDescending(x => x.Number)
                        .Select(x => new object?[] { x.Date, x.DocumentType, x.Number, x.Account, x.Item, x.Warehouse, x.Unit,
                            x.Quantity, x.UnitFactor > 0 ? Math.Round(x.Quantity / x.UnitFactor, 3) : null,
                            x.UnitPrice, x.UnitFactor > 0 ? Math.Round(x.UnitPrice * x.UnitFactor, 3) : null,
                            x.Total, x.Profit, x.Currency, x.IsRefunded ? "refunded" : "recorded" }));
            }
            else
            {
                return BadRequest("error");
            }

            return Ok(new { Tables = tables, StartDate = allOpenDocuments ? (DateTime?)null : start,
                EndDate = allOpenDocuments ? (DateTime?)null : end.AddDays(-1) });
        }

        private async Task<List<ReportDocumentViewModel>> GetOpenDocuments(DateTime? start, DateTime? end, int? accountId,
            int? currencyId, string documentType, CancellationToken cancellationToken)
        {
            var documents = new List<ReportDocumentViewModel>();
            if (documentType != "purchase")
            {
                documents.AddRange(await _context.Sales.AsNoTracking()
                    .Where(x => !x.IsHolded && x.RemainingAmount > 0 &&
                        (!start.HasValue || x.CreationDate >= Utc(start)) && (!end.HasValue || x.CreationDate < Utc(end)) &&
                        (!accountId.HasValue || x.AccountID == accountId) && (!currencyId.HasValue || x.CurrencyID == currencyId))
                    .Select(x => new ReportDocumentViewModel()
                    {
                        DocumentType = "entry5", IsRefunded = x.IsRefunded, Number = x.SaleNo, Date = Local(x.CreationDate), Account = x.Account!.Name ?? "",
                        AccountID = x.AccountID, CurrencyID = x.CurrencyID, Currency = x.Currency!.CurrencyName ?? "",
                        Total = x.TotalAmount, Paid = x.ReceivedAmount, Remaining = x.RemainingAmount
                    }).ToListAsync(cancellationToken));
            }
            if (documentType != "sale")
            {
                documents.AddRange(await _context.Purchases.AsNoTracking()
                    .Where(x => !x.IsHolded && x.RemainingAmount > 0 &&
                        (!start.HasValue || x.CreationDate >= Utc(start)) && (!end.HasValue || x.CreationDate < Utc(end)) &&
                        (!accountId.HasValue || x.AccountID == accountId) && (!currencyId.HasValue || x.CurrencyID == currencyId))
                    .Select(x => new ReportDocumentViewModel()
                    {
                        DocumentType = "entry6", IsRefunded = x.IsRefunded, Number = x.PurchaseNo, Date = Local(x.CreationDate), Account = x.Account!.Name ?? "",
                        AccountID = x.AccountID, CurrencyID = x.CurrencyID, Currency = x.Currency!.CurrencyName ?? "",
                        Total = x.TotalAmount, Paid = x.ReceivedAmount, Remaining = x.RemainingAmount
                    }).ToListAsync(cancellationToken));
            }
            return documents;
        }

        private static void AddOpenDocumentTables(List<ReportDocumentViewModel> documents,
            Action<string, string[], IEnumerable<object?[]>> addTable)
        {
            var today = DateTime.UtcNow.AddMinutes(270).Date;
            addTable("currentOutstanding", ["transactionType", "account", "currency", "docCount", "remainingAmount"],
                documents.GroupBy(x => new { x.DocumentType, x.AccountID, x.Account, x.CurrencyID, x.Currency })
                    // Sort by the original document labels before localizing the rows.
                    .OrderBy(x => x.Key.DocumentType == "entry6" ? "خرید" : "فروش").ThenBy(x => x.Key.Account)
                    .Select(x => new object?[] { x.Key.DocumentType, x.Key.Account, x.Key.Currency, x.Count(), x.Sum(y => y.Remaining) }));
            addTable("openDocuments", ["transactionType", "number", "date", "account", "currency", "totalAmount", "paid", "remainingAmount", "elapsedDays", "purchaseStatus"],
                documents.OrderBy(x => x.Date).ThenBy(x => x.Number).Select(x => new object?[]
                    { x.DocumentType, x.Number, x.Date, x.Account, x.Currency, x.Total, x.Paid, x.Remaining, Math.Max(0, (today - x.Date.Date).Days),
                        x.IsRefunded ? "refunded" : "recorded" }));
        }

        private async Task<List<ReportItemTransactionViewModel>> GetItemTrades(DateTime start, DateTime end, int? accountId,
            int? currencyId, int? itemId, int? warehouseId, int? categoryId, string documentType, CancellationToken cancellationToken)
        {
            var rows = new List<ReportItemTransactionViewModel>();
            if (documentType != "purchase")
            {
                rows.AddRange(await _context.SalesDetails.AsNoTracking()
                    .Where(x => !x.Sale!.IsHolded && x.Sale!.CreationDate >= Utc(start) && x.Sale!.CreationDate < Utc(end) &&
                        (!accountId.HasValue || x.Sale!.AccountID == accountId) && (!currencyId.HasValue || x.Sale!.CurrencyID == currencyId) &&
                        (!itemId.HasValue || x.ItemID == itemId) && (!categoryId.HasValue || x.Item!.CategoryId == categoryId) &&
                        (!warehouseId.HasValue || x.WarehouseID == warehouseId))
                    .Select(x => new ReportItemTransactionViewModel()
                    {
                        DocumentType = "entry5", IsRefunded = x.Sale!.IsRefunded, Number = x.Sale!.SaleNo, Date = Local(x.Sale!.CreationDate), Account = x.Sale!.Account!.Name ?? "",
                        Currency = x.Sale!.Currency!.CurrencyName ?? "", Item = x.Item!.NativeName, Warehouse = x.Warehouse!.Name,
                        Unit = x.UnitConversion!.SubUnit!.Name, UnitFactor = x.UnitConversion!.ExchangedAmount, Quantity = x.Quantity,
                        UnitPrice = x.PerPrice, Total = x.TotalPrice, Profit = x.Profit
                    }).ToListAsync(cancellationToken));
            }
            if (documentType != "sale")
            {
                rows.AddRange(await _context.PurchaseDetails.AsNoTracking()
                    .Where(x => !x.Purchase!.IsHolded && x.Purchase!.CreationDate >= Utc(start) && x.Purchase!.CreationDate < Utc(end) &&
                        (!accountId.HasValue || x.Purchase!.AccountID == accountId) && (!currencyId.HasValue || x.Purchase!.CurrencyID == currencyId) &&
                        (!itemId.HasValue || x.ItemID == itemId) && (!categoryId.HasValue || x.Item!.CategoryId == categoryId) &&
                        (!warehouseId.HasValue || x.WarehouseID == warehouseId))
                    .Select(x => new ReportItemTransactionViewModel()
                    {
                        DocumentType = "entry6", IsRefunded = x.Purchase!.IsRefunded, Number = x.Purchase!.PurchaseNo, Date = Local(x.Purchase!.CreationDate), Account = x.Purchase!.Account!.Name ?? "",
                        Currency = x.Purchase!.Currency!.CurrencyName ?? "", Item = x.Item!.NativeName, Warehouse = x.Warehouse!.Name,
                        Unit = x.UnitConversion!.SubUnit!.Name, UnitFactor = x.UnitConversion!.ExchangedAmount, Quantity = x.Quantity,
                        UnitPrice = x.PerPrice, Total = x.TotalPrice
                    }).ToListAsync(cancellationToken));
            }
            return rows;
        }
    }
}

