using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using NewAccountingSystem.Server.Models.Settings;
using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using NewAccountingSystem.Server.Data;
using NewAccountingSystem.Server.Models;
using NewAccountingSystem.Server.Models.Identity;
using NewAccountingSystem.Server.Services;

namespace NewAccountingSystem.Server.Controllers;

[ApiController]
[Route("api/auth")]
[AutoValidateAntiforgeryToken]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class AuthController(ApplicationDbContext db, PanelAccess access, IAntiforgery csrf, IDataProtectionProvider protection) : ControllerBase
{
    // Only the password codec is shared with the legacy application.
    private static readonly Microsoft.AspNetCore.Identity.PasswordHasher<User> Passwords = new();

    private const string Completed = "InitialSettingsCompleted";

    public record SetupSettings(
        [Required, RegularExpression("En|Ps|Dr")] string SystemLanguage,
        [Required, RegularExpression("En|Ps|Dr")] string InvoiceLanguage,
        [Required, RegularExpression("GREG|HJ")] string SystemDate,
        [Required, RegularExpression("GREG|HJ")] string InvoiceDate,
        [Required, RegularExpression("A4|A5|Thermal")] string SaleInvoicePrintPageType,
        [Range(0, 8)] int NumberOfDecimalsAccounting = 2,
        [Range(0, 8)] int NumberOfDecimalsInventory = 2,
        bool UseArabicNumbers = false);

    private static readonly string[] DisplayKeys = [
        nameof(SetupSettings.SystemLanguage), nameof(SetupSettings.SystemDate),
        nameof(SetupSettings.NumberOfDecimalsAccounting), nameof(SetupSettings.NumberOfDecimalsInventory),
        nameof(SetupSettings.UseArabicNumbers)
    ];

    private static readonly string[] SetupKeys = [
        nameof(SetupSettings.InvoiceLanguage), nameof(SetupSettings.InvoiceDate),
        nameof(SetupSettings.SaleInvoicePrintPageType), Completed, .. DisplayKeys
    ];

    [HttpGet("session")]
    public async Task<IActionResult> Session()
    {
        var admin = User.IsInRole(nameof(UserType.SuperAdmin));
        var companyRequired = admin && !await db.CompanyInformations.AnyAsync();
        var canReadSettings = admin || (User.Identity?.IsAuthenticated == true && (await access.For(User)).Contains("settings"));
        var settings = !companyRequired
            ? await db.Settings.Where(x => (canReadSettings ? SetupKeys.Contains(x.Key!) : DisplayKeys.Contains(x.Key!)))
                .ToDictionaryAsync(x => x.Key!, x => x.Value)
            : null;

        int Precision(string key) => int.TryParse(settings?.GetValueOrDefault(key), out var digits)
            && digits is >= 0 and <= 8 ? digits : 2;
        var accounting = Precision(nameof(SetupSettings.NumberOfDecimalsAccounting));
        var inventory = Precision(nameof(SetupSettings.NumberOfDecimalsInventory));
        var arabic = bool.TryParse(settings?.GetValueOrDefault(nameof(SetupSettings.UseArabicNumbers)), out var enabled) && enabled;
        return Ok(new
        {
            numberOfDecimalsAccounting = accounting,
            numberOfDecimalsInventory = inventory,
            useArabicNumbers = arabic,
            csrfToken = csrf.GetAndStoreTokens(HttpContext).RequestToken,
            setupRequired = !await db.Users.AnyAsync(),
            companyRequired,
            settingsRequired = admin && !companyRequired && settings?.GetValueOrDefault(Completed) != "true",
            systemLanguage = settings?.GetValueOrDefault("SystemLanguage") ?? "En",
            systemDate = settings?.GetValueOrDefault("SystemDate") ?? "GREG",
            settings = !canReadSettings || settings == null ? null : new SetupSettings(
                settings.GetValueOrDefault(nameof(SetupSettings.SystemLanguage)) ?? "En",
                settings.GetValueOrDefault(nameof(SetupSettings.InvoiceLanguage)) ?? "En",
                settings.GetValueOrDefault(nameof(SetupSettings.SystemDate)) ?? "GREG",
                settings.GetValueOrDefault(nameof(SetupSettings.InvoiceDate)) ?? "GREG",
                settings.GetValueOrDefault(nameof(SetupSettings.SaleInvoicePrintPageType)) ?? "A4", accounting, inventory, arabic),
            userName = User.Identity?.Name,
            role = User.FindFirstValue(ClaimTypes.Role)
        });
    }

    [Authorize]
    [HttpPost("settings")]
    public async Task<IActionResult> SaveSettings(SetupSettings request, [FromQuery] bool edit = false)
    {
        await using var transaction = await db.Database.BeginTransactionAsync();
        if (!await db.CompanyInformations.AnyAsync()) return Conflict();
        var rows = await db.Settings.Where(x => SetupKeys.Contains(x.Key!)).ToDictionaryAsync(x => x.Key!);
        var rights = await access.For(User);
        if (!rights.Contains("settings") || !rights.Contains("editSettings")) return Forbid();
        if ((rows.GetValueOrDefault(Completed)?.Value == "true") != edit) return Conflict();
        if (!edit && !User.IsInRole(nameof(UserType.SuperAdmin))) return Forbid();

        void Set(string key, string value)
        {
            if (rows.TryGetValue(key, out var row)) row.Value = value;
            else db.Settings.Add(new Settings { Key = key, Value = value });
        }

        Set(nameof(request.SystemLanguage), request.SystemLanguage);
        Set(nameof(request.InvoiceLanguage), request.InvoiceLanguage);
        Set(nameof(request.SystemDate), request.SystemDate);
        Set(nameof(request.InvoiceDate), request.InvoiceDate);
        Set(nameof(request.SaleInvoicePrintPageType), request.SaleInvoicePrintPageType);
        Set(nameof(request.NumberOfDecimalsAccounting), request.NumberOfDecimalsAccounting.ToString(System.Globalization.CultureInfo.InvariantCulture));
        Set(nameof(request.NumberOfDecimalsInventory), request.NumberOfDecimalsInventory.ToString(System.Globalization.CultureInfo.InvariantCulture));
        Set(nameof(request.UseArabicNumbers), request.UseArabicNumbers ? "true" : "false");
        Set(Completed, "true");
        if (!edit)
            await new JournalLedger(db, User.FindFirstValue(ClaimTypes.NameIdentifier)!)
                .EnsureAccounts(request.SystemLanguage, HttpContext.RequestAborted);
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        return NoContent();
    }

    public record CompanyRequest(
        [Required, MaxLength(200)] string Name,
        [MaxLength(500)] string? Address,
        [MaxLength(40)] string? FirstPhone,
        [MaxLength(40)] string? SecondPhone,
        [MaxLength(254), EmailAddress] string? Email,
        IFormFile? Logo);

    [Authorize(Roles = nameof(UserType.SuperAdmin))]
    [HttpPost("company")]
    [RequestSizeLimit(1_100_000)]
    public Task<IActionResult> CreateCompany([FromForm] CompanyRequest request) => SaveCompany(request, false);

    [Authorize(Roles = "SuperAdmin,Admin")]
    [HttpPut("company")]
    [RequestSizeLimit(1_100_000)]
    public async Task<IActionResult> UpdateCompany([FromForm] CompanyRequest request, [FromForm] bool removeLogo = false)
    {
        if (!PanelAccess.CanManageCompany(User, await access.For(User))) return Forbid();
        if (removeLogo || string.IsNullOrWhiteSpace(request.Address) || string.IsNullOrWhiteSpace(request.FirstPhone))
            return BadRequest();
        return await SaveCompany(request, true);
    }

    private static string? LogoType(byte[] bytes) => bytes switch
    {
        [137, 80, 78, 71, 13, 10, 26, 10, ..] => "image/png",
        [255, 216, 255, ..] => "image/jpeg",
        _ => null
    };

    internal static bool ValidCompanyLogo(string? logo)
    {
        if (string.IsNullOrEmpty(logo) || logo.Length > 1_398_127) return false;
        var parts = logo.Split(',', 2);
        if (parts.Length != 2 || parts[0] is not ("data:image/png;base64" or "data:image/jpeg;base64")) return false;
        try
        {
            var bytes = Convert.FromBase64String(parts[1]);
            return bytes.Length <= 1_048_576 && parts[0] == $"data:{LogoType(bytes)};base64";
        }
        catch (FormatException) { return false; }
    }

    private async Task<IActionResult> SaveCompany(CompanyRequest request, bool edit)
    {
        var logo = string.Empty;
        if (request.Logo is { } file)
        {
            if (file.Length is 0 or > 1_048_576) return BadRequest();
            using var buffer = new MemoryStream();
            await file.CopyToAsync(buffer);
            var bytes = buffer.ToArray();
            var type = LogoType(bytes);
            if (type is null) return BadRequest();
            logo = $"data:{type};base64,{Convert.ToBase64String(bytes)}";
        }

        await using var transaction = await db.Database.BeginTransactionAsync();
        var company = await db.CompanyInformations.OrderBy(c => c.ID).FirstOrDefaultAsync();
        if (!edit && company != null) return Conflict();
        if (edit && request.Logo == null && !ValidCompanyLogo(company?.Logo)) return BadRequest();
        if (company == null)
        {
            company = new CompanyInformation { CreatedByUserId = User.FindFirstValue(ClaimTypes.NameIdentifier)!, CreationDate = DateTime.UtcNow };
            db.CompanyInformations.Add(company);
        }
        company.Name = request.Name.Trim();
        company.Address = request.Address?.Trim() ?? string.Empty;
        company.FirstPhone = request.FirstPhone?.Trim() ?? string.Empty;
        company.SecondPhone = request.SecondPhone?.Trim() ?? string.Empty;
        company.Email = request.Email?.Trim() ?? string.Empty;
        if (!edit || request.Logo != null) company.Logo = logo;
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        return NoContent();
    }

    public record LoginRequest(string UserName, string Password, bool RememberMe = false);

    [HttpPost("login")]
    public async Task<IActionResult> Login(LoginRequest request)
    {
        if (!await db.Users.AnyAsync()) return Conflict();
        var user = await db.Users.SingleOrDefaultAsync(u =>
            EF.Functions.Collate(u.UserName!, "NOCASE") == request.UserName);
        if (user is { IsActive: false }) return Unauthorized(new { message = "This account is inactive." });
        if (user?.PasswordHash is null || Passwords.VerifyHashedPassword(user, user.PasswordHash, request.Password)
            == Microsoft.AspNetCore.Identity.PasswordVerificationResult.Failed)
            return Unauthorized(new { message = "Incorrect username or password." });

        db.UserHistories.Add(new UserHistory
        {
            CreatedByUserId = user.Id,
            CreationDate = DateTime.UtcNow,
            ModelName = "سیسټم ته ننوتل",
            Details = "یوزر سیسټم ته داخل سو."
        });
        await db.SaveChangesAsync();
        return await StartSession(user, request.RememberMe);
    }

    public record SetupRequest(
        string FirstName,
        string LastName, string UserName, string Email,
        string Password, string ConfirmPassword, string RecoveryCode);

    [HttpPost("setup")]
    public async Task<IActionResult> Setup(SetupRequest request)
    {
        if (new[] { request.FirstName, request.LastName, request.UserName }
            .Any(x => string.IsNullOrWhiteSpace(x) || x.Length > 100) ||
            !Regex.IsMatch(request.UserName.Trim(), @"\A[a-zA-Z0-9._@+-]+\z") ||
            request.Email.Length > 254 || !new EmailAddressAttribute().IsValid(request.Email.Trim()) ||
            !Regex.IsMatch(request.RecoveryCode, @"\A[0-9]{6,10}\z"))
            return BadRequest(new { message = "Check your name, username, email and 6–10 digit recovery code." });
        var password = request.Password;
        if (password != request.ConfirmPassword)
            return BadRequest(new { message = "Passwords must match." });
        if (password.Length is < 6 or > 128 || !password.Any(char.IsAsciiLetterUpper) ||
            !password.Any(char.IsAsciiLetterLower) || !password.Any(char.IsAsciiDigit) ||
            password.All(char.IsAsciiLetterOrDigit))
            return BadRequest(new { message = "Use 6–128 characters with uppercase, lowercase, a number and a symbol." });

        // SQLite takes the write lock before the first-user check.
        await using var transaction = await db.Database.BeginTransactionAsync();
        if (await db.Users.AnyAsync()) return Conflict();
        var user = new User
        {
            FirstName = request.FirstName.Trim(), LastName = request.LastName.Trim(),
            UserName = request.UserName.Trim(), Email = request.Email.Trim(),
            UserType = UserType.SuperAdmin, IsActive = true
        };
        user.PasswordHash = Passwords.HashPassword(user, password);
        user.RecoveryCode = "protected:" + protection.CreateProtector("AccountingSystem.RecoveryCode", user.Id)
            .Protect(request.RecoveryCode);
        db.Users.Add(user);
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        return await StartSession(user, false);
    }

    private async Task<IActionResult> StartSession(User user, bool persistent)
    {
        await IssueCookie(HttpContext, user, new AuthenticationProperties { IsPersistent = persistent });
        return NoContent();
    }

    internal static string CredentialVersion(string? hash) =>
        Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(hash ?? "")));

    internal static Task IssueCookie(HttpContext context, User user, AuthenticationProperties properties)
    {
        const string scheme = CookieAuthenticationDefaults.AuthenticationScheme;
        var identity = new ClaimsIdentity(new[]
        {
            new Claim(ClaimTypes.NameIdentifier, user.Id),
            new Claim(ClaimTypes.Name, user.UserName!),
            new Claim(ClaimTypes.Role, user.UserType.ToString()),
            new Claim("credentialVersion", CredentialVersion(user.PasswordHash))
        }, scheme);
        return context.SignInAsync(scheme, new ClaimsPrincipal(identity), properties);
    }

    [HttpPost("logout")]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return NoContent();
    }
}



