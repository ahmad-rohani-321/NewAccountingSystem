namespace NewAccountingSystem.Server.Models.Identity;

public class UserRole
{
    public required string UserId { get; set; }
    public required string RoleId { get; set; }
    public DateTime CreationDate { get; set; }
}
