namespace NewAccountingSystem.Server.Models.Identity;

public class UserHistory : BaseEntity
{
    [System.ComponentModel.DataAnnotations.Required(AllowEmptyStrings = true)]
    public string? ModelName { get; set; }
    [System.ComponentModel.DataAnnotations.Required(AllowEmptyStrings = true)]
    public string? Details { get; set; }
}
