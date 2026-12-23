using System;

namespace NewAccountingSystem.Server.Models.Identity;

public class Permission
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public string? Name { get; set; }
    public PermissionCategory PermissionCategory { get; set; }
}
