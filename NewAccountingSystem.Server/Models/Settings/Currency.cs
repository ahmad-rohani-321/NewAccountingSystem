namespace NewAccountingSystem.Server.Models.Settings;

public class Currency : BaseEntity
{
    [System.ComponentModel.DataAnnotations.Required(AllowEmptyStrings = true)]
    public string? CurrencyName { get; set; }
    [System.ComponentModel.DataAnnotations.Required(AllowEmptyStrings = true)]
    public string? CurrencySymbole { get; set; }
    public bool IsMainCurrency { get; set; }
    public bool IsActive { get; set; } = true;
}
