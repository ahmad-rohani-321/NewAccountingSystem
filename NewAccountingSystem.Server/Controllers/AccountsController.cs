using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NewAccountingSystem.Server.Data;
using NewAccountingSystem.Server.Inventory;
using NewAccountingSystem.Server.Models.Accounting;
using NewAccountingSystem.Server.Models.Shares;
using NewAccountingSystem.Server.Models;
using NewAccountingSystem.Server.Services;
using NewAccountingSystem.Server.Models.Accounts;
using NewAccountingSystem.Server.Models.Identity;

namespace NewAccountingSystem.Server.Controllers;

[ApiController, Authorize, AutoValidateAntiforgeryToken]
[Route("api/accounts")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AccountsController(ApplicationDbContext db, PanelAccess access) : ControllerBase
{
    private record TypeRule(int Id, bool Contact, bool Opening);
    // The walk-in and purchase expense types are reserved for system workflows.
    private static readonly TypeRule[] Rules =
    [
        new(3, true, true), new(4, true, true), new(5, true, true),
        new(9, true, true), new(8, true, true),
        new(1, false, true), new(2, false, true),
        new(6, false, false), new(7, false, false)
    ];

    internal static bool Finance(ClaimsPrincipal user) =>
        user.IsInRole(nameof(UserType.SuperAdmin)) || user.IsInRole(nameof(UserType.Admin)) ||
        user.IsInRole(nameof(UserType.Accountant));

    internal static bool SharesAllowed(ClaimsPrincipal user) =>
        user.IsInRole(nameof(UserType.SuperAdmin)) || user.IsInRole(nameof(UserType.Admin));
    private bool CanCreate(TypeRule type) => type.Id != 8 || SharesAllowed(User);

    private async Task<bool> Authorized() => Finance(User) && (await access.For(User)).Contains("accounts");

    private string Actor => User.FindFirstValue(ClaimTypes.NameIdentifier)!;
    private static readonly TimeZoneInfo Kabul = TimeZoneInfo.FindSystemTimeZoneById("Asia/Kabul");

    [HttpGet("{id:int}/balances")]
    public async Task<IActionResult> Balances(int id, CancellationToken ct)
    {
        if (!await Authorized()) return Forbid();
        var type = await db.Accounts.Where(a => a.ID == id).Select(a => a.AccountTypeID).SingleOrDefaultAsync(ct);
        if (type == 0) return NotFound();
        if (!Rules.Any(r => r.Id == type && CanCreate(r))) return Forbid();
        return Ok(await db.AccountBalances.Where(b => b.AccountID == id).OrderBy(b => b.CurrencyID)
            .Select(b => new { currency = b.Currency!.CurrencyName, balance = b.Balance.ToString() }).ToListAsync(ct));
    }

    public record Activation(bool Active);

    [HttpPost("{id:int}/activation")]
    public async Task<IActionResult> Activate(int id, Activation input, CancellationToken ct)
    {
        if (!await Authorized()) return Forbid();
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var account = await db.Accounts.FindAsync([id], ct);
        if (account == null) return NotFound();
        if (!Rules.Any(r => r.Id == account.AccountTypeID && CanCreate(r))) return Forbid();
        if (account.IsActive == input.Active) return NoContent();
        account.IsActive = input.Active;
        db.UserHistories.Add(new UserHistory
        {
            CreatedByUserId = Actor, CreationDate = DateTime.UtcNow,
            ModelName = input.Active ? "activate" : "deactivate", Details = $"{account.Code} · {account.Name}"
        });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return NoContent();
    }

    [HttpGet("{id:int}/funding")]
    public async Task<IActionResult> Funding(int id, CancellationToken ct)
    {
        if (!await Authorized()) return Forbid();
        var type = await db.Accounts.Where(a => a.ID == id).Select(a => a.AccountTypeID).SingleOrDefaultAsync(ct);
        if (type != 9 && (type != 8 || !SharesAllowed(User))) return Forbid();
        var sources = db.Accounts.Where(a => a.IsActive && (a.AccountTypeID == 1 || type == 8 && a.AccountTypeID == 2));
        if (type == 9)
        {
            var main = await db.Currencies.FirstOrDefaultAsync(c => c.IsMainCurrency, ct);
            if (main == null) return BadRequest(new { error = "salaryCurrency" });
            return Ok(new { currency = main.CurrencyName, currencyId = main.ID,
                sources = await sources.OrderBy(a => a.Name).Select(a => new { a.ID, a.Code, a.Name,
                    balance = db.AccountBalances.Where(b => b.AccountID == a.ID && b.CurrencyID == main.ID)
                        .Select(b => b.Balance.ToString()).FirstOrDefault() ?? "0" }).ToListAsync(ct) });
        }
        return Ok(new
        {
            sources = await sources.OrderBy(a => a.Name).Select(a => new { a.ID, a.Code, a.Name }).ToListAsync(ct),
            currencies = await db.Currencies.Where(c => c.IsActive).OrderByDescending(c => c.IsMainCurrency)
                .Select(c => new { c.ID, name = c.CurrencyName }).ToListAsync(ct),
            history = await db.Shares.Where(s => s.AccountId == id).OrderByDescending(s => s.CreationDate)
                .ThenByDescending(s => s.ID).Select(s => new { s.ID, date = s.CreationDate, currency = s.Currency!.CurrencyName,
                    currencyAmount = s.Amount.ToString(), s.Remarks }).ToListAsync(ct)
        });
    }

    public record SalaryInput(int Source, int Currency, int Month, decimal Amount, string? Remarks);

    [HttpPost("{id:int}/salary")]
    public async Task<IActionResult> Salary(int id, SalaryInput input, CancellationToken ct)
    {
        if (!await Authorized()) return Forbid();
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        if (input.Month is < 1 or > 12 || input.Amount < 0 ||
            !await db.Accounts.AnyAsync(a => a.ID == id && a.AccountTypeID == 9, ct) ||
            !await db.Accounts.AnyAsync(a => a.ID == input.Source && a.IsActive && a.AccountTypeID == 1, ct))
            return BadRequest(new { error = "invalid" });
        if (!await db.Currencies.AnyAsync(c => c.ID == input.Currency && c.IsMainCurrency, ct))
            return BadRequest(new { error = "salaryCurrency" });
        var available = await db.AccountBalances.Where(b => b.AccountID == input.Source && b.CurrencyID == input.Currency)
            .Select(b => b.Balance).FirstOrDefaultAsync(ct);
        if (input.Amount > available) return BadRequest(new { error = "salaryLimit" });
        var now = DateTime.UtcNow;
        var note = input.Remarks ?? "";
        if (input.Amount > 0)
        {
            // Pay the employee, then clear the employee balance against the payable control.
            var ledger = new JournalLedger(db, Actor);
            await ledger.Transfer(input.Source, id, input.Currency, input.Amount, 15, note, now, ct);
            await ledger.Offset(id, input.Currency, -input.Amount, 15, note, now, ct);
        }
        db.Salery.Add(new MonthlySalery { EmployeeID = id, TreasureAccountID = input.Source,
            Month = input.Month, GivenAmount = input.Amount, Remarks = note, CreatedByUserId = Actor, CreationDate = now });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return NoContent();
    }

    public record ShareInput(int Source, int Currency, DateOnly Date, decimal Amount, string? Remarks);

    [HttpPost("{id:int}/shares")]
    public async Task<IActionResult> DepositShare(int id, ShareInput input, CancellationToken ct)
    {
        if (!SharesAllowed(User) || !await Authorized()) return Forbid();
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var now = DateTime.UtcNow;
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(now, Kabul));
        var contributor = await db.Accounts.SingleOrDefaultAsync(a => a.ID == id && a.AccountTypeID == 8 && a.IsActive, ct);
        var source = await db.Accounts.SingleOrDefaultAsync(a => a.ID == input.Source && a.IsActive &&
            (a.AccountTypeID == 1 || a.AccountTypeID == 2), ct);
        if (contributor == null || source == null || input.Date == default || input.Date > today ||
            input.Amount <= 0 || string.IsNullOrWhiteSpace(input.Remarks) ||
            !await db.Currencies.AnyAsync(c => c.ID == input.Currency && c.IsActive, ct))
            return BadRequest(new { error = "invalidShare" });
        var date = input.Date == today ? now : TimeZoneInfo.ConvertTimeToUtc(input.Date.ToDateTime(TimeOnly.MinValue), Kabul);
        var note = input.Remarks.Trim();
        await new JournalLedger(db, Actor).Transfer(id, input.Source, input.Currency, input.Amount, 11, note, date, ct);
        db.Shares.Add(new Share { AccountId = id, CurrencyId = input.Currency, Amount = input.Amount,
            CreatedByUserId = Actor, CreationDate = date, Remarks = note });
        db.UserHistories.Add(new UserHistory { ModelName = "shares", CreatedByUserId = Actor, CreationDate = date,
            Details = $"{contributor.Name} · {input.Amount} · {source.Name}" });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return NoContent();
    }

    private static bool SameGroup(int original, TypeRule target) =>
        Rules.Any(r => r.Id == original && r.Contact == target.Contact && (r.Id == 8) == (target.Id == 8));

    [HttpGet("{id:int}")]
    public async Task<IActionResult> Edit(int id, CancellationToken ct)
    {
        if (!await Authorized()) return Forbid();
        var account = await db.Accounts.FindAsync([id], ct);
        if (account == null) return NotFound();
        var rule = Rules.SingleOrDefault(r => r.Id == account.AccountTypeID);
        if (rule == null || !CanCreate(rule)) return Forbid();
        var available = await db.AccountTypes.Select(x => x.ID).ToListAsync(ct);
        var contact = rule.Contact ? await db.AccountContacts.Where(x => x.AccountID == id)
            .Select(x => new ContactInput(x.FirstPhone, x.SecondPhone, x.Email, x.Address, x.NIC))
            .FirstOrDefaultAsync(ct) : null;
        return Ok(new
        {
            account = new { account.Name, account.Code, typeId = rule.Id }, contact,
            types = Rules.Where(r => available.Contains(r.Id) && SameGroup(rule.Id, r))
                .Select(r => new { r.Id, r.Contact, opening = false })
        });
    }

    [HttpGet("creation")]
    public async Task<IActionResult> Options(CancellationToken ct)
    {
        if (!await Authorized()) return Forbid();
        var available = await db.AccountTypes.Select(x => x.ID).ToListAsync(ct);
        var codes = await db.Accounts.Where(x => x.Code!.StartsWith("ACC")).Select(x => x.Code!).ToListAsync(ct);
        var highest = codes.Select(code => int.TryParse(code.AsSpan(3), out var n) ? n : 0).DefaultIfEmpty().Max();
        var currencies = await db.Currencies.Where(c => c.IsActive)
            .OrderByDescending(c => c.IsMainCurrency).ThenBy(c => c.ID)
            .Select(c => new { id = c.ID, name = c.CurrencyName, symbol = c.CurrencySymbole, main = c.IsMainCurrency })
            .ToListAsync(ct);
        return Ok(new
        {
            nextCode = $"ACC{(long)highest + 1:D3}",
            types = Rules.Where(r => available.Contains(r.Id) && CanCreate(r)),
            currencies
        });
    }

    public record ContactInput(string? FirstPhone, string? SecondPhone, string? Email, string? Address, string? Nic);
    public record OpeningInput(int CurrencyId, decimal Amount);
    public record CreateInput(int TypeId, string? Name, string? Code, ContactInput? Contact, OpeningInput[]? Balances);

    [HttpPost]
    [HttpPut("{id:int}")]
    public async Task<IActionResult> Save(CreateInput input, CancellationToken ct, [FromRoute] int? id = null)
    {
        if (!await Authorized()) return Forbid();
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var result = await SaveOne(input, id, ct);
        if (result is OkObjectResult) await transaction.CommitAsync(ct);
        return result;
    }

    private static readonly string[][] SheetHeaders =
    [
        ["Account type", "Account name", "Code", "Primary phone", "Secondary phone", "National ID", "Email", "Address"],
        ["حساب ډول", "د حساب نوم", "کوډ", "لومړۍ شمېره", "دوهمه شمېره", "تذکره", "برېښنالیک", "پته"],
        ["نوع حساب", "نام حساب", "کد", "شماره تماس اول", "شماره تماس دوم", "تذکره", "ایمیل", "آدرس"]
    ];
    private static readonly string[][] SheetTypes =
    [
        ["Cash treasury", "Bank", "Customer", "Supplier", "Customer and supplier", "Income", "Expense", "Shareholder", "Employee"],
        ["تجرۍ", "بانک", "پیریدونکی", "عرضه کوونکی", "معامله کوونکی", "عواید", "مصارف", "شریک", "کارمند"],
        ["صندوق نقدی", "بانک", "مشتری", "عرضه‌کننده", "مشتری و عرضه‌کننده", "عواید", "مصارف", "شریک", "کارمند"]
    ];

    private async Task<(string[][] Headers, int[] CurrencyIds)> WorkbookHeaders(CancellationToken ct)
    {
        var currencies = await db.Currencies.Where(c => c.IsActive)
            .OrderByDescending(c => c.IsMainCurrency).ThenBy(c => c.ID)
            .Select(c => new { c.ID, c.CurrencyName }).ToListAsync(ct);
        string[] balance = ["Opening balance", "اولنی بلانس", "بیلانس ابتدایی"];
        var headers = SheetHeaders.Select((fields, i) => fields.Concat(currencies.Select(c =>
            $"{balance[i]} · {c.CurrencyName} (#{c.ID})")).ToArray()).ToArray();
        return (headers, currencies.Select(c => c.ID).ToArray());
    }

    [HttpGet("template")]
    public async Task<IActionResult> Template(string language, CancellationToken ct, [FromQuery] bool contactsOnly = false)
    {
        if (!await Authorized()) return Forbid();
        var index = language switch { "ps" => 1, "fa" => 2, _ => 0 };
        var available = await db.AccountTypes.Select(x => x.ID).ToListAsync(ct);
        var types = Rules.Where(r => available.Contains(r.Id) && CanCreate(r))
            .Where(r => !contactsOnly || (r.Contact && r.Id != 8))
            .Select(r => SheetTypes[index][r.Id - 1]).ToArray();
        var labels = (await WorkbookHeaders(ct)).Headers[index];
        return File(ItemImportWorkbook.Template("Accounts", language, labels, 100, [1, 2, 3, 4, 5, 6, 7],
            types, [], [("A", "ItemCategories", labels[0])]),
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "Accounts.xlsx");
    }

    [HttpPost("workbook")]
    public async Task<IActionResult> ReadWorkbook(IFormFile file, CancellationToken ct)
    {
        if (!await Authorized()) return Forbid();
        var invalid = BadRequest(new { error = "invalidAccountWorkbook" });
        if (file.Length is <= 0 or > ItemImportWorkbook.MaxFileSize ||
            !file.FileName.EndsWith(".xlsx", StringComparison.OrdinalIgnoreCase)) return invalid;
        var (headers, currencyIds) = await WorkbookHeaders(ct);
        try
        {
            using var stream = file.OpenReadStream();
            var rows = ItemImportWorkbook.Read(stream, headers, 100, strict: true);
            if (rows.Count == 0) return invalid;
            foreach (var cells in rows)
            {
                var type = Rules.FirstOrDefault(r => SheetTypes.Any(names =>
                    names[r.Id - 1].Equals(cells[0], StringComparison.OrdinalIgnoreCase)));
                if (type == null || !CanCreate(type) ||
                    !type.Contact && cells.Skip(3).Take(5).Any(x => x != "") ||
                    !type.Opening && cells.Skip(8).Any(x => x != "" && x != "0"))
                    return BadRequest(new { error = "accountSheetRow", row = rows.IndexOf(cells) + 2 });
                cells[0] = type.Id.ToString();
            }
            return Ok(new { rows, currencyIds });
        }
        catch (Exception e) when (e is IOException or InvalidDataException or System.Xml.XmlException or ArgumentException)
        {
            return invalid;
        }
    }

    [HttpPost("bulk")]
    public async Task<IActionResult> Bulk(CreateInput[] rows, CancellationToken ct)
    {
        if (!await Authorized()) return Forbid();
        if (rows.Length is < 1 or > 100 || rows.Any(x => x == null))
            return BadRequest(new { error = "bulkLimit" });

        // Each row sees earlier inserts for duplicate checks. Any failure rolls back the batch.
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        for (var i = 0; i < rows.Length; i++)
        {
            var result = await SaveOne(rows[i], null, ct);
            if (result is OkObjectResult) continue;
            if (result is ObjectResult failure)
                return StatusCode(failure.StatusCode ?? 400, new { row = i + 1, detail = failure.Value });
            return result;
        }
        await transaction.CommitAsync(ct);
        return Ok(new { count = rows.Length });
    }

    private async Task<IActionResult> SaveOne(CreateInput input, int? id, CancellationToken ct)
    {
        var rule = Rules.SingleOrDefault(r => r.Id == input.TypeId);
        if (rule == null) return BadRequest(new { error = "accountTypeRequired" });
        if (!CanCreate(rule)) return Forbid();

        var name = input.Name?.Trim();
        var code = input.Code?.Trim();
        if (string.IsNullOrEmpty(name)) return BadRequest(new { error = "accountNameRequired" });
        if (string.IsNullOrEmpty(code)) return BadRequest(new { error = "accountCodeRequired" });
        if (rule.Contact && string.IsNullOrWhiteSpace(input.Contact?.FirstPhone))
            return BadRequest(new { error = "phoneRequired" });
        if (!rule.Contact && input.Contact != null) return BadRequest(new { error = "invalid" });

        var entries = input.Balances ?? [];
        if ((id != null || !rule.Opening) && entries.Length != 0) return BadRequest(new { error = "openingUnavailable" });
        if (entries.Any(x => x == null) || entries.DistinctBy(x => x.CurrencyId).Count() != entries.Length)
            return BadRequest(new { error = "invalidBalance" });

        if (!await db.AccountTypes.AnyAsync(x => x.ID == rule.Id, ct))
            return BadRequest(new { error = "accountTypeRequired" });
        var actor = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var now = DateTime.UtcNow;
        var account = id == null
            ? new Account { IsActive = true, CreatedByUserId = actor, CreationDate = now }
            : await db.Accounts.FindAsync([id.Value], ct);
        if (account == null) return NotFound();
        if (id != null && !SameGroup(account.AccountTypeID, rule)) return Forbid();
        var others = db.Accounts.Where(x => x.ID != account.ID);
        if (await others.AnyAsync(x => x.Name == name, ct))
            return Conflict(new { error = "duplicateAccountName" });
        if (await others.AnyAsync(x => x.Code == code, ct))
            return Conflict(new { error = "duplicateAccountCode" });

        var ids = entries.Select(x => x.CurrencyId).ToArray();
        if (ids.Length > 0 && await db.Currencies.CountAsync(c => c.IsActive && ids.Contains(c.ID), ct) != ids.Length)
            return BadRequest(new { error = "invalidBalance" });

        account.Name = name;
        account.Code = code;
        account.AccountTypeID = rule.Id;
        if (id == null) db.Accounts.Add(account);
        if (input.Contact is { } contact)
        {
            var details = id == null ? null : await db.AccountContacts.FirstOrDefaultAsync(x => x.AccountID == account.ID, ct);
            if (details == null)
            {
                details = new AccountContacts { Account = account, CreatedByUserId = actor, CreationDate = now };
                db.AccountContacts.Add(details);
            }
            details.FirstPhone = contact.FirstPhone!.Trim();
            details.SecondPhone = contact.SecondPhone?.Trim() ?? string.Empty;
            details.Email = contact.Email?.Trim() ?? string.Empty;
            details.Address = contact.Address?.Trim() ?? string.Empty;
            details.NIC = contact.Nic?.Trim() ?? string.Empty;
        }

        if (entries.Any(e => e.Amount != 0))
        {
            await db.SaveChangesAsync(ct);
            var ledger = new JournalLedger(db, actor);
            foreach (var entry in entries.Where(e => e.Amount != 0))
                await ledger.Offset(account.ID, entry.CurrencyId, entry.Amount, 1, string.Empty, now, ct);
        }
        db.UserHistories.Add(new UserHistory
        {
            ModelName = id == null ? "accountCreated" : "accountUpdated", Details = $"{code} · {name}",
            CreatedByUserId = actor, CreationDate = now
        });
        await db.SaveChangesAsync(ct);
        return Ok(new { id = account.ID, account.Name, account.Code });
    }
}
