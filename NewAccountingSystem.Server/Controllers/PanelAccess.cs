using Microsoft.EntityFrameworkCore;
using NewAccountingSystem.Server.Data;
using NewAccountingSystem.Server.Models;
using NewAccountingSystem.Server.Models.Identity;
using System.Security.Claims;

namespace NewAccountingSystem.Server.Controllers;

public sealed class PanelAccess(ApplicationDbContext db)
{
    public static readonly Dictionary<string, PermissionCategory> Catalog = new()
    {
        ["journal"] = PermissionCategory.Accounting,
        ["itemPrices"] = PermissionCategory.Accounting,
        ["items"] = PermissionCategory.Inventory,
        ["stock"] = PermissionCategory.Inventory,
        ["stockHistory"] = PermissionCategory.Inventory,
        ["minAlerts"] = PermissionCategory.Inventory,
        ["warehouses"] = PermissionCategory.Inventory,
        ["categories"] = PermissionCategory.Inventory,
        ["units"] = PermissionCategory.Inventory,
        ["accounts"] = PermissionCategory.People,
        ["sales"] = PermissionCategory.Sales,
        ["purchases"] = PermissionCategory.Purchases,
        ["SalesDashboard"] = PermissionCategory.Reports,
        ["PurchasesDashboard"] = PermissionCategory.Reports,
        ["AccountBalancesDashboard"] = PermissionCategory.Reports,
        ["BalanceSheet"] = PermissionCategory.Reports,
        ["StockCard"] = PermissionCategory.Reports,
        ["WarehouseActivity"] = PermissionCategory.Reports,
        ["ItemTradeHistory"] = PermissionCategory.Reports,
        ["PaymentRegister"] = PermissionCategory.Reports,
        ["CreditTrades"] = PermissionCategory.Reports,
        ["AccountStatement"] = PermissionCategory.Reports,
        ["activity"] = PermissionCategory.Reports,
        ["allRecords"] = PermissionCategory.Reports,
        ["settings"] = PermissionCategory.Settings,
        ["backupRestore"] = PermissionCategory.Settings,
        ["editSettings"] = PermissionCategory.Settings,
        ["users"] = PermissionCategory.UserManagement,
        ["createUser"] = PermissionCategory.UserManagement,
        ["editUser"] = PermissionCategory.UserManagement,
        ["assign"] = PermissionCategory.UserManagement
    };

    internal static bool CanManageCompany(ClaimsPrincipal user, HashSet<string> grants) =>
        user.IsInRole(nameof(UserType.SuperAdmin)) ||
        (user.IsInRole(nameof(UserType.Admin)) && grants.Contains("settings") && grants.Contains("editSettings"));

    public async Task<HashSet<string>> For(ClaimsPrincipal principal)
    {
        if (principal.IsInRole(nameof(UserType.SuperAdmin))) return [.. Catalog.Keys];
        var grants = await Grants(principal.FindFirstValue(ClaimTypes.NameIdentifier)!);
        if (!principal.IsInRole(nameof(UserType.Admin)))
        {
            grants.Remove("backupRestore");
            grants.RemoveWhere(key => key switch
            {
                "SalesDashboard" => !principal.IsInRole(nameof(UserType.Seller)),
                "PurchasesDashboard" => !principal.IsInRole(nameof(UserType.Purchaser)),
                "AccountBalancesDashboard" => !principal.IsInRole(nameof(UserType.Accountant)),
                "BalanceSheet" or "StockCard" or "WarehouseActivity" or "ItemTradeHistory" or
                "PaymentRegister" or "CreditTrades" or "AccountStatement" => true,
                _ => false
            });
        }
        if (!principal.IsInRole(nameof(UserType.Admin)) && !principal.IsInRole(nameof(UserType.Seller)))
            grants.Remove("sales");
        return grants;
    }

    // CreatedByUserId identifies the grantor. Legacy rows without an explicit recipient grant no access.
    private IQueryable<int> GrantIds(string id) => db.Database.SqlQuery<int>(
        $"SELECT GrantId AS Value FROM PanelGrantRecipients WHERE UserId = {id}");

    private Task<bool> HasRecipients() => db.Database.SqlQueryRaw<int>(
        "SELECT 1 AS Value FROM sqlite_master WHERE type='table' AND name='PanelGrantRecipients'").AnyAsync();

    public async Task<HashSet<string>> Grants(string id)
    {
        if (!await HasRecipients()) return [];
        var ids = await GrantIds(id).ToListAsync();
        var keys = await db.UserPermissions.Where(g => ids.Contains(g.ID))
            .Select(g => g.PermissionId!).ToListAsync();
        return keys.Where(Catalog.ContainsKey).ToHashSet();
    }

    public async Task<HashSet<string>> OutsideScope(HashSet<string> rights)
    {
        if (!await HasRecipients()) return [];
        var grants = db.Database.SqlQueryRaw<Recipient>(
            "SELECT GrantId, UserId FROM PanelGrantRecipients");
        var ids = from recipient in grants
                  join assignment in db.UserPermissions on recipient.GrantId equals assignment.ID
                  where assignment.PermissionId != "messages" && !rights.Contains(assignment.PermissionId!)
                  select recipient.UserId;
        return (await ids.Distinct().ToListAsync()).ToHashSet();
    }

    private sealed class Recipient
    {
        public int GrantId { get; set; }
        public required string UserId { get; set; }
    }

    // Called only inside the same write transaction as the user change.
    public async Task Replace(string actor, string recipient, string[] keys)
    {
        await db.Database.ExecuteSqlRawAsync("""
            CREATE TABLE IF NOT EXISTS PanelGrantRecipients (
                GrantId INTEGER PRIMARY KEY REFERENCES UserPermissions(ID) ON DELETE CASCADE,
                UserId TEXT NOT NULL REFERENCES Users(Id) ON DELETE CASCADE
            )
            """);
        await db.Database.ExecuteSqlRawAsync(
            "CREATE INDEX IF NOT EXISTS IX_PanelGrantRecipients_UserId ON PanelGrantRecipients(UserId)");
        var ids = await GrantIds(recipient).ToListAsync();
        var current = await db.UserPermissions.Where(g => ids.Contains(g.ID)).ToListAsync();
        foreach (var grant in current.Where(g => g.PermissionId != null && Catalog.ContainsKey(g.PermissionId)
            && !keys.Contains(g.PermissionId)))
        {
            await db.Database.ExecuteSqlAsync($"DELETE FROM PanelGrantRecipients WHERE GrantId = {grant.ID}");
            db.UserPermissions.Remove(grant);
        }

        var existing = await db.Permissions.Select(p => p.Id).ToListAsync();
        foreach (var (key, category) in Catalog)
            if (!existing.Contains(key))
                db.Permissions.Add(new Permission { Id = key, Name = key, PermissionCategory = category });

        var added = keys.Except(current.Select(g => g.PermissionId)).Select(key => new UserPermission
        {
            CreatedByUserId = actor, PermissionId = key, CreationDate = DateTime.UtcNow
        }).ToList();
        db.UserPermissions.AddRange(added);
        await db.SaveChangesAsync();
        foreach (var grant in added)
            await db.Database.ExecuteSqlAsync(
                $"INSERT INTO PanelGrantRecipients (GrantId, UserId) VALUES ({grant.ID}, {recipient})");
    }
}
