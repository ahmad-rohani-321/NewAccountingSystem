using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NewAccountingSystem.Server.Data;
using NewAccountingSystem.Server.Services;
using NewAccountingSystem.Server.Models.Accounting;
using NewAccountingSystem.Server.Models.Accounts;
using NewAccountingSystem.Server.Models.Identity;

namespace NewAccountingSystem.Server.Controllers;

[Authorize, ApiController, AutoValidateAntiforgeryToken]
[Route("api/transactions")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class TransactionsController(ApplicationDbContext db, PanelAccess access, IWebHostEnvironment env) : ControllerBase
{
    private string Actor => User.FindFirstValue(ClaimTypes.NameIdentifier)!;
    private string Folder => Path.Combine(env.ContentRootPath, "App_Data", "Journal");
    private static readonly TimeZoneInfo Kabul = TimeZoneInfo.FindSystemTimeZoneById("Asia/Kabul");
    private static string Number(decimal value) => value.ToString(CultureInfo.InvariantCulture);
    private async Task<bool> CanPost() => AccountsController.Finance(User) && (await access.For(User)).Contains("journal");
    private IQueryable<JournalEntry> Visible(HashSet<string> rights) => rights.Contains("allRecords")
        ? db.JournalEntries : db.JournalEntries.Where(j => j.CreatedByUserId == Actor);

    // The choices on the reference entry form are narrower than the general journal type list.
    private static int[] CreditTypes(int debit) => debit switch
    {
        1 or 2 => [1, 2, 3, 4, 5, 7, 8, 9, 10],
        3 or 4 or 5 or 10 => [1, 2, 3, 4, 5, 10],
        6 or 8 or 9 => [1, 2],
        _ => []
    };

    private static (int Debit, int Credit) Types(int debit, int credit) => (debit, credit) switch
    {
        (1, 1 or 2) => (4, 3),
        (2, 1 or 2) => (3, 4),
        (3 or 4 or 5 or 10, 3 or 4 or 5 or 10) => (11, 11),
        (6, 1 or 2) => (13, 13),
        (1 or 2, 7) => (14, 14),
        _ => (4, 3)
    };

    [HttpGet("options")]
    public async Task<IActionResult> Options(CancellationToken ct)
    {
        if (!(await access.For(User)).Contains("journal")) return Forbid();
        var accounts = await db.Accounts.Where(a => a.IsActive).OrderBy(a => a.ID)
            .Select(a => new { a.ID, a.Name, a.Code, type = a.AccountTypeID }).ToListAsync(ct);
        return Ok(new
        {
            accounts = accounts.Select(a => new { a.ID, a.Name, a.Code, a.type, credits = CreditTypes(a.type) }),
            currencies = await db.Currencies.Where(c => c.IsActive).OrderByDescending(c => c.IsMainCurrency)
                .ThenBy(c => c.ID).Select(c => new { c.ID, name = c.CurrencyName }).ToListAsync(ct)
        });
    }

    [HttpGet]
    public async Task<IActionResult> Report(DateOnly? start, DateOnly? end, int? accountId, int? currencyId, CancellationToken ct)
    {
        var rights = await access.For(User);
        if (!rights.Contains("journal")) return Forbid();
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, Kabul));
        start ??= today;
        end ??= today;
        if (start > end || end == DateOnly.MaxValue) return BadRequest(new { error = "historyDates" });
        var from = TimeZoneInfo.ConvertTimeToUtc(start.Value.ToDateTime(TimeOnly.MinValue), Kabul);
        var until = TimeZoneInfo.ConvertTimeToUtc(end.Value.AddDays(1).ToDateTime(TimeOnly.MinValue), Kabul);
        var query = Visible(rights).Where(j => j.CreationDate >= from && j.CreationDate < until);
        if (accountId > 0) query = query.Where(j => j.AccountID == accountId);
        if (currencyId > 0) query = query.Where(j => j.CurrencyID == currencyId);
        var rows = await query.OrderBy(j => j.ID).Select(j => new
        {
            j.ID, j.CreationDate, account = j.Account!.Name, referencedAccount = j.ReferencedAccount!.Name,
            j.AccountID, j.ReferencedAccountId, j.CurrencyID, currency = j.Currency!.CurrencyName,
            type = j.TransactionTypeID, typeName = j.TransactionType!.TypeName, j.Credit, j.Debit, j.Balance, j.Remarks, j.ChequePhoto
        }).ToListAsync(ct);
        return Ok(rows.Select(j => new
        {
            j.ID, date = DateTime.SpecifyKind(j.CreationDate, DateTimeKind.Utc), j.account, j.referencedAccount,
            j.AccountID, j.ReferencedAccountId, j.CurrencyID, j.currency, j.type, j.typeName,
            credit = Number(j.Credit), debit = Number(j.Debit), balance = Number(j.Balance), j.Remarks,
            document = string.IsNullOrEmpty(j.ChequePhoto) ? null : $"/api/transactions/{j.ID}/document"
        }));
    }

    [HttpGet("{id:int}/document")]
    public async Task<IActionResult> Document(int id, CancellationToken ct)
    {
        var rights = await access.For(User);
        if (!rights.Contains("journal")) return Forbid();
        var file = await Visible(rights).Where(j => j.ID == id).Select(j => j.ChequePhoto).SingleOrDefaultAsync(ct);
        if (string.IsNullOrEmpty(file) || Path.GetFileName(file) != file) return NotFound();
        var path = Path.Combine(Folder, file);
        if (!System.IO.File.Exists(path)) return NotFound();
        return PhysicalFile(path, Path.GetExtension(file).ToLowerInvariant() == ".png" ? "image/png" : "image/jpeg");
    }

    private Task<AccountBalance?> FindBalance(int account, int currency, CancellationToken ct) =>
        db.AccountBalances.OrderBy(b => b.ID).FirstOrDefaultAsync(b => b.AccountID == account && b.CurrencyID == currency, ct);

    private async Task<decimal> Rate(int currency, CancellationToken ct) =>
        await db.CurrencyExchanges.Where(x => x.SubCurrencyID == currency).OrderByDescending(x => x.ID)
            .Select(x => (decimal?)x.CurrencyExchangeRate).FirstOrDefaultAsync(ct) ?? 1m;

    [HttpGet("preview")]
    public async Task<IActionResult> Preview(int debitId, int debitCurrency, int creditId, int creditCurrency,
        decimal amount, CancellationToken ct)
    {
        if (!await CanPost()) return Forbid();
        var debit = (await FindBalance(debitId, debitCurrency, ct))?.Balance ?? 0m;
        var credit = (await FindBalance(creditId, creditCurrency, ct))?.Balance ?? 0m;
        var dr = await Rate(debitCurrency, ct);
        var cr = await Rate(creditCurrency, ct);
        try
        {
            var converted = debitCurrency == creditCurrency ? amount : Math.Round(amount / (dr / cr), 3);
            return Ok(new
            {
                debitAfter = Number(debit - amount), creditAfter = Number(credit + converted),
                debit = Number(debit), credit = Number(credit), converted = Number(converted),
                debitRate = Number(dr), creditRate = Number(cr)
            });
        }
        catch (ArithmeticException) { return BadRequest(new { error = "transactionRate" }); }
    }

    public sealed record Posting(DateOnly? Date, int DebitId, int CreditId, int DebitCurrency,
        int CreditCurrency, decimal Amount, string? Remarks, IFormFile? Image);

    [HttpPost]
    [RequestSizeLimit(6_000_000)]
    public async Task<IActionResult> Post([FromForm] Posting input, CancellationToken ct)
    {
        if (!await CanPost()) return Forbid();
        if (input.Date == null || input.Amount <= 0 || string.IsNullOrWhiteSpace(input.Remarks) ||
            input.DebitId == input.CreditId) return BadRequest(new { error = "transactionRequired" });
        if (input.Image != null && !await ItemsController.ValidImage(input.Image, 5_000_000, ct))
            return BadRequest(new { error = "transactionImage" });

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var debit = await db.Accounts.FindAsync([input.DebitId], ct);
        var credit = await db.Accounts.FindAsync([input.CreditId], ct);
        if (debit is not { IsActive: true } || credit is not { IsActive: true } ||
            !CreditTypes(debit.AccountTypeID).Contains(credit.AccountTypeID))
            return BadRequest(new { error = "transactionPair" });
        var currencies = new[] { input.DebitCurrency, input.CreditCurrency }.Distinct().ToArray();
        if (await db.Currencies.CountAsync(c => c.IsActive && currencies.Contains(c.ID), ct) != currencies.Length)
            return BadRequest(new { error = "transactionRequired" });

        var actor = Actor;
        var now = DateTime.UtcNow;
        var recorded = input.Date.Value == DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(now, Kabul)) ? now :
            TimeZoneInfo.ConvertTimeToUtc(input.Date.Value.ToDateTime(TimeOnly.MinValue), Kabul);
        var from = await FindBalance(debit.ID, input.DebitCurrency, ct);
        var dr = await Rate(input.DebitCurrency, ct);
        var cr = await Rate(input.CreditCurrency, ct);
        var types = Types(debit.AccountTypeID, credit.AccountTypeID);
        var shares = debit.AccountTypeID == 8 || credit.AccountTypeID == 8;
        var photo = input.Image == null ? "" : Guid.NewGuid().ToString("N") + Path.GetExtension(input.Image.FileName).ToLowerInvariant();
        JournalEntry[] entries;
        try
        {
            if (dr <= 0 || cr <= 0) return BadRequest(new { error = "transactionRate" });
            if (debit.AccountTypeID is 1 or 2 && (from?.Balance ?? 0) < input.Amount)
                return BadRequest(new { error = "transactionFunds" });
            var converted = input.DebitCurrency == input.CreditCurrency
                ? input.Amount : Math.Round(input.Amount / (dr / cr), 3);
            if (converted <= 0) return BadRequest(new { error = "transactionRate" });
            entries = await new JournalLedger(db, actor).Post(
                new(debit.ID, input.DebitCurrency, input.Amount, types.Debit),
                new(credit.ID, input.CreditCurrency, converted, types.Credit),
                input.Remarks, recorded, photo, ct);
        }
        catch (ArithmeticException) { return BadRequest(new { error = "transactionRate" }); }
        db.UserHistories.Add(new UserHistory
        {
            CreatedByUserId = actor, CreationDate = now, ModelName = shares ? "shareTransfer" : "journal",
            Details = $"{debit.Name} → {credit.Name} · {Number(input.Amount)}"
        });
        string? written = null;
        try
        {
            if (input.Image != null)
            {
                Directory.CreateDirectory(Folder);
                var path = Path.Combine(Folder, photo);
                await using var stream = System.IO.File.Open(path, FileMode.CreateNew, FileAccess.Write);
                written = path;
                await input.Image.CopyToAsync(stream, ct);
            }
            await db.SaveChangesAsync(ct);
            if (shares)
            {
                // The current JournalEntry model has no IsShareRelated column.
                await db.Database.ExecuteSqlRawAsync("""
                    CREATE TABLE IF NOT EXISTS ShareJournalEntries (
                        EntryId INTEGER PRIMARY KEY REFERENCES JournalEntries(ID) ON DELETE CASCADE
                    )
                    """, ct);
                foreach (var entry in entries)
                    await db.Database.ExecuteSqlAsync($"INSERT INTO ShareJournalEntries (EntryId) VALUES ({entry.ID})", ct);
            }
            await tx.CommitAsync(ct);
        }
        catch
        {
            if (written != null) System.IO.File.Delete(written);
            throw;
        }
        return NoContent();
    }
}
