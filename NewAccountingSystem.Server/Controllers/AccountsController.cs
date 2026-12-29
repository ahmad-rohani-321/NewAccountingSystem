using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NewAccountingSystem.Server.Data;
using NewAccountingSystem.Server.Models;
using NewAccountingSystem.Server.Models.Accounting;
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

    private bool CanCreate(TypeRule type) => type.Id != 8 ||
        User.IsInRole(nameof(UserType.SuperAdmin)) || User.IsInRole(nameof(UserType.Admin));

    private async Task<bool> Authorized() => Finance(User) && (await access.For(User)).Contains("accounts");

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

        foreach (var entry in entries.Where(e => e.Amount != 0))
        {
            var balance = new AccountBalance
            {
                Account = account, CurrencyID = entry.CurrencyId, Balance = entry.Amount,
                CreatedByUserId = actor, CreationDate = now
            };
            // Preserve the signed opening debit convention of the reference ledger.
            db.JournalEntries.Add(new JournalEntry
            {
                AccountBalance = balance, TransactionTypeID = 1, Balance = entry.Amount,
                Credit = Math.Max(0m, entry.Amount), Debit = Math.Min(0m, entry.Amount),
                Remarks = string.Empty, ChequePhoto = string.Empty,
                CreatedByUserId = actor, CreationDate = now
            });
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
