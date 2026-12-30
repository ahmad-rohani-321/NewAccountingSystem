using System;
using System.ComponentModel.DataAnnotations.Schema;
using NewAccountingSystem.Server.Models.Accounts;
using NewAccountingSystem.Server.Models.Settings;

namespace NewAccountingSystem.Server.Models.Accounting;

public class JournalEntry : BaseEntity
{
    public decimal Debit { get; set; }
    public decimal Credit { get; set; }
    public decimal Balance { get; set; }
    [System.ComponentModel.DataAnnotations.Required(AllowEmptyStrings = true)]
    public string? ChequePhoto { get; set; }
    [System.ComponentModel.DataAnnotations.Required(AllowEmptyStrings = true)]
    public string? Remarks { get; set; }
    public int CurrencyID { get; set; }
    [ForeignKey(nameof(CurrencyID))]
    public Currency? Currency { get; set; }

    public int TransactionTypeID { get; set; }
    [ForeignKey(nameof(TransactionTypeID))]
    public JournalTransactionType? TransactionType { get; set; }
    public int AccountID { get; set; }
    [ForeignKey(nameof(AccountID))]
    public Account? Account { get; set; }

    public int ReferencedAccountId { get; set; }
    
    [ForeignKey(nameof(ReferencedAccountId))]
    public Account? ReferencedAccount { get; set; }
}
