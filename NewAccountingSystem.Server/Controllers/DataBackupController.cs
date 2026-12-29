using NewAccountingSystem.Server.Data;
using NewAccountingSystem.Server.Models.Identity;
using NewAccountingSystem.Server.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using System.Security.Cryptography;

using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.Cookies;

namespace NewAccountingSystem.Server.Controllers;

[Authorize(Roles = "SuperAdmin,Admin")]
[Route("api/[controller]")]
[ApiController]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class DataBackupController(ApplicationBackupService backup, ApplicationDbContext context,
    PanelAccess access, ILogger<DataBackupController> logger) : ControllerBase
{
    [HttpPost("Download")]
    [ExclusiveDataBackup]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Download([FromForm] string? password)
    {
        if (!(await access.For(User)).Contains("backupRestore")) return Forbid();
        if (string.IsNullOrWhiteSpace(password) || password.Length < 12 || password.Length > 128)
        {
            return BadRequest(new { error = "backupRule" });
        }
        try
        {
            return File(backup.CreateProtectedBackup(password), "application/octet-stream", $"AccountingSystem-backup-{DateTime.UtcNow.AddMinutes(270):yyyy-MM-dd-HHmmss}.asbackup");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SqliteException or InvalidDataException)
        {
            logger.LogError(ex, "Could not create an application backup.");
            return StatusCode(StatusCodes.Status500InternalServerError, new { error = "backupFailed" });
        }
    }

    [HttpPost("Restore")]
    [ExclusiveDataBackup]
    [ValidateAntiForgeryToken]
    [RequestSizeLimit(ApplicationBackupService.MaxArchiveSize + 65536)]
    [RequestFormLimits(MultipartBodyLengthLimit = ApplicationBackupService.MaxArchiveSize)]
    public async Task<IActionResult> Restore([FromForm] IFormFile? file, [FromForm] string? password, CancellationToken cancellationToken)
    {
        if (!(await access.For(User)).Contains("backupRestore")) return Forbid();
        return await RestoreBackup(file, password, cancellationToken);
    }

    [AllowAnonymous]
    [HttpPost("RestoreSetup")]
    [ExclusiveDataBackup]
    [ValidateAntiForgeryToken]
    [RequestSizeLimit(ApplicationBackupService.MaxArchiveSize + 65536)]
    [RequestFormLimits(MultipartBodyLengthLimit = ApplicationBackupService.MaxArchiveSize)]
    public async Task<IActionResult> RestoreSetup(CancellationToken cancellationToken)
    {
        if (await context.Users.AnyAsync(cancellationToken))
        {
            return Forbid();
        }
        if (!Request.HasFormContentType)
        {
            return BadRequest(new { error = "backupFile" });
        }

        var form = await Request.ReadFormAsync(cancellationToken);
        var file = form.Files.GetFile("file");
        if (!string.Equals(Path.GetExtension(file?.FileName), ".asbackup", StringComparison.OrdinalIgnoreCase))
        {
            return BadRequest(new { error = "backupFile" });
        }

        return await RestoreBackup(file, form["password"].ToString(), cancellationToken);
    }

    [HttpPost("Reset")]
    [ExclusiveDataBackup]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Reset([FromForm] string? password, CancellationToken cancellationToken)
    {
        if (!(await access.For(User)).Contains("backupRestore")) return Forbid();
        var user = await context.Users.SingleOrDefaultAsync(u => u.Id == User.FindFirstValue(ClaimTypes.NameIdentifier), cancellationToken);
        if (user?.PasswordHash == null || string.IsNullOrEmpty(password) || new PasswordHasher<User>().VerifyHashedPassword(user, user.PasswordHash, password) == PasswordVerificationResult.Failed)
        {
            return BadRequest(new { error = "adminWrong" });
        }

        try
        {
            await backup.ResetAsync(cancellationToken);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SqliteException or InvalidDataException)
        {
            logger.LogError(ex, "Could not reset the application data.");
            return StatusCode(StatusCodes.Status500InternalServerError, new { error = "backupFailed" });
        }

        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return NoContent();
    }

    private async Task<IActionResult> RestoreBackup(IFormFile? file, string? password, CancellationToken cancellationToken)
    {
        var extension = Path.GetExtension(file?.FileName)?.ToLowerInvariant();
        if (file == null || file.Length == 0 || file.Length > ApplicationBackupService.MaxArchiveSize ||
            extension is not (".asbackup" or ".zip"))
        {
            return BadRequest(new { error = "backupFile" });
        }
        if (extension == ".asbackup" && (string.IsNullOrWhiteSpace(password) || password.Length > 128))
        {
            return BadRequest(new { error = "backupRule" });
        }

        try
        {
            await backup.RestoreAsync(file, extension == ".asbackup" ? password : null, cancellationToken);
        }
        catch (CryptographicException)
        {
            return BadRequest(new { error = "backupWrong" });
        }
        catch (InvalidDataException)
        {
            return BadRequest(new { error = "backupInvalid" });
        }
        catch (SqliteException ex) when (ex.SqliteErrorCode is 1 or 11 or 26)
        {
            return BadRequest(new { error = "backupInvalid" });
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SqliteException)
        {
            logger.LogError(ex, "Could not restore the application backup.");
            return StatusCode(StatusCodes.Status500InternalServerError, new { error = "backupFailed" });
        }

        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return NoContent();
    }
}
