using System;
using System.ComponentModel.DataAnnotations.Schema;

namespace NewAccountingSystem.Server.Models.Identity;

public class UserPermission : BaseEntity
{
    public string? PermissionId { get; set; }
    [ForeignKey(nameof(PermissionId))]
    public Permission? Permission { get; set; }
}
