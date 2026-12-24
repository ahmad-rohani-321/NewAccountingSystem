using System;
using System.ComponentModel.DataAnnotations.Schema;
using NewAccountingSystem.Server.Models.Identity;

namespace NewAccountingSystem.Server.Models.Messaging;

public class Messages : BaseEntity
{
    [System.ComponentModel.DataAnnotations.Required(AllowEmptyStrings = true)]
    public string? ToUser { get; set; }
    [ForeignKey(nameof(ToUser))]
    public User? User { get; set; }
}