namespace NewAccountingSystem.Server.Models.Identity;

public class Role
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public string? Name { get; set; }
    public string? NormalizedName { get; set; }
    public string? ConcurrencyStamp { get; set; } = Guid.NewGuid().ToString();
    public string PashtoName { get; set; } = string.Empty;
}
