namespace NewAccountingSystem.Server.Models.Identity
{
    public class User
    {
        public string Id { get; set; } = Guid.NewGuid().ToString();
        public string? UserName { get; set; }
        public string FirstName { get; set; } = string.Empty;
        public string LastName { get; set; } = string.Empty;
        public string ProfilePhoto { get; set; } = string.Empty;
        public string RecoveryCode { get; set; } = string.Empty;
        public string? Email { get; set; }
        public string? PasswordHash { get; set; }
        public string? PhoneNumber { get; set; }
        public UserType UserType { get; set; }
        public bool IsActive { get; set; } = true;
    }
}
