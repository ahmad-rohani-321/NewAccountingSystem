using System.ComponentModel.DataAnnotations.Schema;
using NewAccountingSystem.Server.Models.Accounts;
using NewAccountingSystem.Server.Models.Settings;

namespace NewAccountingSystem.Server.Models.Shares;

public class Share : BaseEntity
{
    public int AccountId { get; set; }
    public int CurrencyId { get; set; }
    public decimal Amount { get; set; }
    [System.ComponentModel.DataAnnotations.Required(AllowEmptyStrings = true)]
    public string? Remarks { get; set; }

    [ForeignKey(nameof(AccountId))]
    public Account? Account { get; set; }


    [ForeignKey(nameof(CurrencyId))]
    public Currency? Currency { get; set; }
}
