using System;
using System.ComponentModel.DataAnnotations.Schema;

namespace NewAccountingSystem.Server.Models.Accounts;

public class Account : BaseEntity
{
    [System.ComponentModel.DataAnnotations.Required(AllowEmptyStrings = true)]
    public string? Name { get; set; }
    [System.ComponentModel.DataAnnotations.Required(AllowEmptyStrings = true)]
    public string? Code { get; set; }
    public bool IsActive { get; set; }
    public int AccountTypeID { get; set; }
    [ForeignKey(nameof(AccountTypeID))]
    public AccountType? AccountType { get; set; }
}