using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using NewAccountingSystem.Server.Models.Accounting;
using NewAccountingSystem.Server.Models.Accounts;

namespace NewAccountingSystem.Server.Services;

// An account can have balances in several currencies. Each posting must retain its own currency.
public sealed class JournalMapping(ModelCustomizerDependencies dependencies) : RelationalModelCustomizer(dependencies)
{
    public override void Customize(ModelBuilder modelBuilder, DbContext context)
    {
        base.Customize(modelBuilder, context);
        var entry = modelBuilder.Entity<JournalEntry>();
        entry.HasOne(j => j.Currency).WithMany().HasForeignKey(j => j.CurrencyID).OnDelete(DeleteBehavior.Restrict);
        entry.HasIndex(j => new { j.AccountID, j.CurrencyID });
        entry.HasOne(j => j.Account).WithMany().HasForeignKey(j => j.AccountID).OnDelete(DeleteBehavior.Restrict);
        entry.HasOne(j => j.ReferencedAccount).WithMany().HasForeignKey(j => j.ReferencedAccountId).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<AccountBalance>().HasIndex(b => new { b.AccountID, b.CurrencyID }).IsUnique();
        modelBuilder.Entity<Account>().HasIndex(a => a.AccountTypeID).IsUnique()
            .HasFilter("AccountTypeID IN (10, 12, 13)");
    }
}
