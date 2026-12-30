using Microsoft.EntityFrameworkCore;
using NewAccountingSystem.Server.Data;
using NewAccountingSystem.Server.Models.Accounting;
using NewAccountingSystem.Server.Models.Accounts;

namespace NewAccountingSystem.Server.Services;

internal sealed class JournalLedger(ApplicationDbContext db, string actor)
{
    internal const int WalkIn = 10, Payable = 12, Receivable = 13;

    internal async Task EnsureAccounts(string language, CancellationToken ct)
    {
        var existing = await db.Accounts.Where(a => a.AccountTypeID == WalkIn ||
            a.AccountTypeID == Payable || a.AccountTypeID == Receivable)
            .Select(a => a.AccountTypeID).ToListAsync(ct);
        void Create(int type, string code, string english, string pashto, string dari)
        {
            if (existing.Contains(type)) return;
            db.Accounts.Add(new Account
            {
                AccountTypeID = type, Code = code, IsActive = true,
                Name = language switch { "Ps" => pashto, "Dr" => dari, _ => english },
                CreationDate = DateTime.UtcNow, CreatedByUserId = actor
            });
        }
        Create(WalkIn, "SYS-WALKIN", "Walk-in", "عادي مشتری", "مشتری گذری");
        Create(Payable, "SYS-AP", "Accounts payable", "ورکول کېدونکي حسابونه", "حساب‌های پرداختنی");
        Create(Receivable, "SYS-AR", "Accounts receivable", "اخیستل کېدونکي حسابونه", "حساب‌های دریافتنی");
        await db.SaveChangesAsync(ct);
    }

    // Older installations can have completed setup before these accounts existed.
    private async Task<int> Control(int type, CancellationToken ct)
    {
        var query = db.Accounts.Where(a => a.AccountTypeID == type).Select(a => a.ID);
        var id = await query.SingleOrDefaultAsync(ct);
        if (id != 0) return id;
        var language = await db.Settings.Where(s => s.Key == "SystemLanguage").Select(s => s.Value).SingleOrDefaultAsync(ct);
        await EnsureAccounts(language ?? "En", ct);
        return await query.SingleAsync(ct);
    }

    internal async Task Offset(int account, int currency, decimal amount, int type, string remarks,
        DateTime date, CancellationToken ct = default)
    {
        if (amount == 0) return;
        // Refunds must use the same control account as the original invoice.
        var control = await Control(type switch
        {
            5 or 8 or 9 => Receivable,
            6 or 7 or 10 => Payable,
            _ => amount > 0 ? Receivable : Payable
        }, ct);
        await Transfer(amount > 0 ? control : account, amount > 0 ? account : control,
            currency, Math.Abs(amount), type, remarks, date, ct);
    }

    internal Task<JournalEntry[]> Transfer(int debit, int credit, int currency, decimal amount,
        int type, string remarks, DateTime date, CancellationToken ct = default) =>
        Post(new(debit, currency, amount, type), new(credit, currency, amount, type), remarks, date, "", ct);

    internal readonly record struct Leg(int Account, int Currency, decimal Amount, int Type);

    // The caller commits the document, both journal lines and both balances together.
    internal async Task<JournalEntry[]> Post(Leg debit, Leg credit, string remarks, DateTime date,
        string photo, CancellationToken ct)
    {
        if (db.Database.CurrentTransaction == null)
            throw new InvalidOperationException("Journal postings require a transaction.");
        if (debit.Account == credit.Account || debit.Amount <= 0 || credit.Amount <= 0 ||
            (debit.Currency == credit.Currency && debit.Amount != credit.Amount))
            throw new ArgumentException("Invalid journal pair.");

        var from = await Balance(debit, date, ct);
        var to = await Balance(credit, date, ct);
        from.Balance -= debit.Amount;
        to.Balance += credit.Amount;
        JournalEntry Line(Leg leg, int other, decimal balance, bool outgoing) => new()
        {
            AccountID = leg.Account, ReferencedAccountId = other, CurrencyID = leg.Currency,
            Debit = outgoing ? leg.Amount : 0, Credit = outgoing ? 0 : leg.Amount,
            Balance = balance, TransactionTypeID = leg.Type, CreationDate = date,
            CreatedByUserId = actor, Remarks = remarks, ChequePhoto = photo
        };
        JournalEntry[] entries = [Line(debit, credit.Account, from.Balance, true),
            Line(credit, debit.Account, to.Balance, false)];
        db.JournalEntries.AddRange(entries);
        return entries;
    }

    private async Task<AccountBalance> Balance(Leg leg, DateTime date, CancellationToken ct)
    {
        // Invoice and payment can touch the same new balance before SaveChanges.
        var balance = db.AccountBalances.Local.FirstOrDefault(b =>
            b.AccountID == leg.Account && b.CurrencyID == leg.Currency);
        balance ??= await db.AccountBalances.OrderBy(b => b.ID).FirstOrDefaultAsync(b =>
            b.AccountID == leg.Account && b.CurrencyID == leg.Currency, ct);
        if (balance != null) return balance;
        return db.AccountBalances.Add(new AccountBalance
        {
            AccountID = leg.Account, CurrencyID = leg.Currency, CreationDate = date, CreatedByUserId = actor
        }).Entity;
    }
}
