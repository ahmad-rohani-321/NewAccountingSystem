using System;
using System.ComponentModel.DataAnnotations.Schema;

namespace NewAccountingSystem.Server.Models.Accounts;

public class AccountContacts : BaseEntity
{
    [System.ComponentModel.DataAnnotations.Required(AllowEmptyStrings = true)]
    public string? FirstPhone { get; set; }
    [System.ComponentModel.DataAnnotations.Required(AllowEmptyStrings = true)]
    public string? SecondPhone { get; set; }
    [System.ComponentModel.DataAnnotations.Required(AllowEmptyStrings = true)]
    public string? Email { get; set; }
    [System.ComponentModel.DataAnnotations.Required(AllowEmptyStrings = true)]
    public string? Address { get; set; }
    [System.ComponentModel.DataAnnotations.Required(AllowEmptyStrings = true)]
    public string? NIC { get; set; }

    public int AccountID { get; set; }
    [ForeignKey(nameof(AccountID))]
    public Account? Account { get; set; }
}
