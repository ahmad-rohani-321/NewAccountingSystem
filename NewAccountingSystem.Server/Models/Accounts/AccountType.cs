using System;
using System.ComponentModel.DataAnnotations;

namespace NewAccountingSystem.Server.Models.Accounts;

public class AccountType
{
    [Key]
    public int ID { get; set; }
    [System.ComponentModel.DataAnnotations.Required(AllowEmptyStrings = true)]
    public string? Name { get; set; }
}
