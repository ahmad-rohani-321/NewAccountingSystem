using System;
using System.ComponentModel.DataAnnotations.Schema;
using NewAccountingSystem.Server.Models.Settings;

namespace NewAccountingSystem.Server.Models.Accounts;

public class AccountBalance : BaseEntity
{
    public decimal Balance { get; set; }

    public int CurrencyID { get; set; }
    [ForeignKey(nameof(CurrencyID))]
    public Currency? Currency { get; set; }
    public int AccountID { get; set; }
    [ForeignKey(nameof(AccountID))]
    public Account? Account { get; set; }
}
