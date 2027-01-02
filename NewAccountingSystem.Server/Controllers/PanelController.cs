using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NewAccountingSystem.Server.Data;
using NewAccountingSystem.Server.Models;
using NewAccountingSystem.Server.Models.Identity;

namespace NewAccountingSystem.Server.Controllers;

[ApiController, Authorize, AutoValidateAntiforgeryToken]
[Route("api/panel")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class PanelController(ApplicationDbContext db, PanelAccess access) : ControllerBase
{
    private string Actor => User.FindFirstValue(ClaimTypes.NameIdentifier)!;
    private bool Super => User.IsInRole(nameof(UserType.SuperAdmin));

    [HttpGet("logo")]
    public async Task<IActionResult> Logo()
    {
        var logo = await db.CompanyInformations.OrderBy(c => c.ID).Select(c => c.Logo).FirstOrDefaultAsync();
        if (string.IsNullOrEmpty(logo)) return NotFound();
        var type = logo.Split(',', 2)[0] switch
        {
            "data:image/png;base64" => "image/png",
            "data:image/jpeg;base64" => "image/jpeg",
            _ => null
        };
        if (type is null) return NotFound();
        try { return File(Convert.FromBase64String(logo[(logo.IndexOf(',') + 1)..]), type); }
        catch (FormatException) { return NotFound(); }
    }

    [HttpGet]
    public async Task<IActionResult> Overview()
    {
        var brand = await db.CompanyInformations.OrderBy(c => c.ID).Select(c => new { c.Name, c.Address, c.FirstPhone, c.SecondPhone, c.Email,
            HasLogo = c.Logo != null && (c.Logo.StartsWith("data:image/png;base64,") || c.Logo.StartsWith("data:image/jpeg;base64,")) })
            .FirstOrDefaultAsync();
        var company = brand?.Name;
        if (company == null || !await db.Settings.AnyAsync(s => s.Key == "InitialSettingsCompleted" && s.Value == "true"))
            return Conflict();

        var grants = await access.For(User);
        if (PanelAccess.CanManageCompany(User, grants)) grants.Add("companyInformation");
        var counts = new Dictionary<string, int>();
        async Task Count(string key, IQueryable<object> query)
        {
            if (grants.Contains(key)) counts[key] = await query.CountAsync();
        }
        bool all = grants.Contains("allRecords");
        await Count("sales", db.Sales.Where(x => all || x.CreatedByUserId == Actor));
        await Count("purchases", db.Purchases.Where(x => all || x.CreatedByUserId == Actor));
        await Count("items", db.Items);
        if (!AccountsController.Finance(User)) grants.Remove("accounts");
        await Count("accounts", db.Accounts.Where(a => a.AccountTypeID == 1 || a.AccountTypeID == 2 ||
            a.AccountTypeID == 6 || a.AccountTypeID == 7));
        if (InventoryController.Manager(User))
            await Count("stock", db.StockBalances.Where(b => b.Quantity > 0)
                .Select(b => new { b.ItemID, b.WarehouseID }).Distinct());
        await Count("warehouses", db.WareHouses);
        await Count("journal", db.JournalEntries.Where(x => all || x.CreatedByUserId == Actor));
        await Count("users", db.Users);
        await Count("activity", db.UserHistories.Where(x => all || x.CreatedByUserId == Actor));
        return Ok(new
        {
            canCreateAccount = grants.Contains("accounts") && AccountsController.Finance(User),
            canViewContributors = grants.Contains("accounts") && AccountsController.SharesAllowed(User),
            canManageCurrencies = AccountsController.Finance(User),
            canPostTransactions = grants.Contains("journal") && AccountsController.Finance(User),
            canManageInventory = InventoryController.Manager(User),
            company, hasLogo = brand!.HasLogo, companyInfo = brand,
            grants = grants.Where(key => key == "itemPrices" ? AccountsController.Finance(User) :
                key is not ("stockHistory" or "stock" or "minAlerts") || InventoryController.Manager(User))
                .Append("messages").Append("currencies").Append("profile"),
            counts, actor = Actor,
            profile = await db.Users.Where(u => u.Id == Actor)
                .Select(u => new { name = u.FirstName + " " + u.LastName, u.FirstName, u.LastName, u.UserName, u.Email, u.ProfilePhoto }).SingleAsync(),
            unread = await db.MessageDetails.CountAsync(m => m.Message!.ToUser == Actor && m.Message.CreatedByUserId == m.CreatedByUserId && m.CreatedByUserId != Actor && !m.IsRead),
            categories = PanelAccess.Catalog.Where(p => grants.Contains(p.Key))
                .GroupBy(p => p.Value).Select(g => new { name = g.Key.ToString(), keys = g.Select(p => p.Key) }),
            roles = Enum.GetValues<UserType>().Where(x => x != UserType.SuperAdmin && (Super || x != UserType.Admin))
                .Select(x => x.ToString())
        });
    }

    [HttpGet("records/{section}")]
    public async Task<IActionResult> Records(string section, [FromQuery] int page = 1, [FromQuery] string? search = null,
        [FromQuery] int? accountType = null, [FromQuery] string? sort = null, [FromQuery] bool descending = true,
        [FromQuery] bool full = false)
    {
        var grants = await access.For(User);
        var accountList = section is "accounts" or "accountManagement" or "contributors";
        if (!grants.Contains(accountList ? "accounts" : section)) return Forbid();
        if (accountList && !AccountsController.Finance(User)) return Forbid();
        if (section == "contributors" && !AccountsController.SharesAllowed(User)) return Forbid();
        if (section == "stock" && !InventoryController.Manager(User)) return Forbid();
        if (page is < 1 or > 1000000 || search?.Length > 120) return BadRequest();
        var term = search?.Trim().ToLowerInvariant() ?? "";
        bool all = grants.Contains("allRecords");
        async Task<IActionResult> List<T>(IQueryable<T> query)
        {
            const int size = 15;
            return Ok(new { total = await query.CountAsync(), rows = await query.Skip((page - 1) * size).Take(size).ToListAsync() });
        }
        if (section is "warehouses" or "categories" or "units")
        {
            var records = section switch
            {
                "warehouses" => db.WareHouses.Select(x => new { x.ID, x.Name, x.Description, x.IsActive }),
                "categories" => db.Categories.Select(x => new { x.ID, x.Name, x.Description, x.IsActive }),
                _ => db.Units.Select(x => new { x.ID, x.Name, x.Description, x.IsActive })
            };
            if (term.Length > 0)
                records = records.Where(x => (x.ID.ToString() + " " + x.Name + " " + x.Description).ToLower().Contains(term));
            var ordered = sort switch
            {
                null or "id" => sort != null && descending ? records.OrderByDescending(x => x.ID) : records.OrderBy(x => x.ID),
                "name" => descending ? records.OrderByDescending(x => x.Name.ToLower()) : records.OrderBy(x => x.Name.ToLower()),
                "description" => descending ? records.OrderByDescending(x => x.Description.ToLower()) : records.OrderBy(x => x.Description.ToLower()),
                "isActive" => descending ? records.OrderByDescending(x => x.IsActive) : records.OrderBy(x => x.IsActive),
                _ => null
            };
            return ordered == null ? BadRequest() : await List(ordered.ThenBy(x => x.ID));
        }
        if (accountList)
        {
            int[] group = section switch
            {
                "accountManagement" => [3, 4, 5, 9, 10],
                "contributors" => [8],
                _ => [1, 2, 6, 7]
            };
            var types = await db.AccountTypes.Where(t => group.Contains(t.ID)).OrderBy(t => t.ID).Select(t => t.ID).ToListAsync();
            if (accountType.HasValue && !types.Contains(accountType.Value)) return BadRequest();
            var accounts = db.Accounts.AsNoTracking().Where(a => group.Contains(a.AccountTypeID));
            var people = section != "accounts";
            if (people) accounts = accounts.Where(a => db.AccountContacts.Any(c => c.AccountID == a.ID));
            if (accountType.HasValue) accounts = accounts.Where(x => x.AccountTypeID == accountType.Value);
            if (term.Length > 0) accounts = accounts.Where(x => (x.Name + " " + x.Code).ToLower().Contains(term)
                || x.ID.ToString() == term || people && db.AccountContacts.Any(c => c.AccountID == x.ID &&
                    ((c.FirstPhone ?? "") + " " + c.SecondPhone + " " + c.NIC + " " + c.Email + " " + c.Address).ToLower().Contains(term)));
            var ordered = sort switch
            {
                null => accounts.OrderByDescending(x => x.ID),
                "id" => descending ? accounts.OrderByDescending(x => x.ID) : accounts.OrderBy(x => x.ID),
                "name" => descending ? accounts.OrderByDescending(x => x.Name!.ToLower()) : accounts.OrderBy(x => x.Name!.ToLower()),
                "code" => descending ? accounts.OrderByDescending(x => x.Code!.ToLower()) : accounts.OrderBy(x => x.Code!.ToLower()),
                "accountType" => descending ? accounts.OrderByDescending(x => x.AccountTypeID) : accounts.OrderBy(x => x.AccountTypeID),
                "isActive" => descending ? accounts.OrderByDescending(x => x.IsActive) : accounts.OrderBy(x => x.IsActive),
                "date" => descending ? accounts.OrderByDescending(x => x.CreationDate) : accounts.OrderBy(x => x.CreationDate),
                _ => null
            };
            if (ordered == null) return BadRequest();
            const int size = 15;
            IQueryable<Models.Accounts.Account> listing = ordered.ThenByDescending(x => x.ID);
            if (!full) listing = listing.Skip((page - 1) * size).Take(size);
            var records = await listing
                .Select(x => new { x.ID, x.Name, x.Code, accountType = x.AccountTypeID, x.IsActive, date = x.CreationDate })
                .ToListAsync();
            var ids = records.Select(x => x.ID).ToArray();
            var contacts = await db.AccountContacts.Where(c => people && ids.Contains(c.AccountID))
                .Select(c => new { c.AccountID, c.FirstPhone, c.SecondPhone, nic = c.NIC, c.Email, c.Address }).ToListAsync();
            var byId = contacts.ToLookup(c => c.AccountID);
            var rows = records.Select(x => new { x.ID, x.Name, x.Code, x.accountType, x.IsActive, x.date,
                contact = byId[x.ID].FirstOrDefault() });
            return Ok(new { types, total = await accounts.CountAsync(), rows });
        }
        if (section == "users")
        {
            const int size = 15;
            var users = db.Users.AsNoTracking().Where(u =>
                (u.FirstName + " " + u.LastName + " " + u.UserName).ToLower().Contains(term));
            var editable = grants.Contains("assign") || grants.Contains("editUser");
            var outside = editable && !Super ? await access.OutsideScope(grants) : [];
            var rows = await users.OrderBy(u => u.UserName).ThenBy(u => u.Id)
                .Skip((page - 1) * size).Take(size)
                .Select(u => new { u.Id, name = u.FirstName + " " + u.LastName, u.UserName, u.ProfilePhoto,
                    role = u.UserType.ToString(), u.IsActive,
                    canEdit = editable && u.Id != Actor && u.UserType != UserType.SuperAdmin
                        && (Super || u.UserType != UserType.Admin) && !outside.Contains(u.Id) })
                .ToListAsync();
            return Ok(new { total = await users.CountAsync(), rows });
        }
        return section switch
        {
            "items" => await List(db.Items.Where(x => (x.NativeName + " " + x.SKU + " " + x.AliasName).ToLower().Contains(term))
                .OrderByDescending(x => x.ID).Select(x => new { name = x.NativeName, sku = x.SKU, category = x.Category!.Name, x.MinimumQuantity, x.IsActive })),
            "stock" => await List(db.StockBalances.Where(x => (x.Item!.NativeName + " " + x.Warehouse!.Name + " " + x.Item.SKU).ToLower().Contains(term))
                .OrderByDescending(x => x.ID).Select(x => new { name = x.Item!.NativeName, sku = x.Item.SKU, warehouse = x.Warehouse!.Name, x.Quantity })),
            "journal" => await List(db.JournalEntries.Where(x => (all || x.CreatedByUserId == Actor) &&
                    (x.Account!.Name + " " + x.Remarks).ToLower().Contains(term))
                .OrderByDescending(x => x.ID).Select(x => new { date = x.CreationDate, account = x.Account!.Name,
                    x.Debit, x.Credit, x.Balance, currency = x.Currency!.CurrencySymbole, x.Remarks })),
            "sales" => await List(db.Sales.Where(x => (all || x.CreatedByUserId == Actor) &&
                    (x.SaleNo.ToString() + " " + x.Account!.Name).ToLower().Contains(term))
                .OrderByDescending(x => x.ID).Select(x => new { number = x.SaleNo, date = x.CreationDate, account = x.Account!.Name,
                    x.TotalAmount, x.ReceivedAmount, x.RemainingAmount, currency = x.Currency!.CurrencySymbole })),
            "purchases" => await List(db.Purchases.Where(x => (all || x.CreatedByUserId == Actor) &&
                    (x.PurchaseNo.ToString() + " " + x.Account!.Name).ToLower().Contains(term))
                .OrderByDescending(x => x.ID).Select(x => new { number = x.PurchaseNo, date = x.CreationDate, account = x.Account!.Name,
                    x.TotalAmount, x.ReceivedAmount, x.RemainingAmount, currency = x.Currency!.CurrencySymbole })),
            "activity" => await List(db.UserHistories.Where(x => (all || x.CreatedByUserId == Actor) &&
                    (x.CreatedByUser.UserName + " " + x.ModelName + " " + x.Details).ToLower().Contains(term))
                .OrderByDescending(x => x.ID).Select(x => new { date = x.CreationDate, userName = x.CreatedByUser.UserName, action = x.ModelName, details = x.Details })),
            _ => NotFound()
        };
    }

    private bool CanTarget(User target) => target.Id != Actor && target.UserType != UserType.SuperAdmin
        && (Super || target.UserType != UserType.Admin);

    [HttpGet("users/{id}")]
    public async Task<IActionResult> GetUser(string id)
    {
        var rights = await access.For(User);
        if (!rights.Contains("users") || !(rights.Contains("assign") || rights.Contains("editUser"))) return Forbid();
        var target = await db.Users.FindAsync(id);
        if (target == null) return NotFound();
        var keys = await access.Grants(id);
        if (!CanTarget(target) || !keys.IsSubsetOf(rights)) return Forbid();
        return Ok(new { target.Id, target.UserName, target.FirstName, target.LastName, target.Email,
            target.IsActive, role = target.UserType.ToString(), grants = keys });
    }

    public record UserInput(
        string? Id, [Required, RegularExpression(@"[a-zA-Z0-9._@+-]{1,100}")] string UserName,
        [Required, MaxLength(100)] string FirstName, [Required, MaxLength(100)] string LastName,
        [Required, EmailAddress, MaxLength(254)] string Email, string Role, bool IsActive,
        string? Password, string[] Grants);

    [HttpPost("users")]
    public async Task<IActionResult> SaveUser(UserInput input)
    {
        await using var tx = await db.Database.BeginTransactionAsync();
        var rights = await access.For(User);
        var create = input.Id == null;
        if (!rights.Contains("users") || (create ? !rights.Contains("createUser") :
            !(rights.Contains("editUser") || rights.Contains("assign")))) return Forbid();
        if (!Enum.TryParse<UserType>(input.Role, out var role) || !Enum.IsDefined(role) || role == UserType.SuperAdmin ||
            (!Super && role == UserType.Admin) || input.Grants.Any(k => !rights.Contains(k))) return Forbid();

        var target = create ? new User() : await db.Users.FindAsync(input.Id);
        if (target == null) return NotFound();
        if (!create && !CanTarget(target)) return Forbid();
        var current = create ? new HashSet<string>() : await access.Grants(target.Id);
        if (!current.IsSubsetOf(rights) || (!rights.Contains("assign") && !current.SetEquals(input.Grants))) return Forbid();
        if (create || rights.Contains("editUser"))
        {
            if (await db.Users.AnyAsync(x => x.Id != target.Id &&
                (EF.Functions.Collate(x.UserName!, "NOCASE") == input.UserName || EF.Functions.Collate(x.Email!, "NOCASE") == input.Email)))
                return Conflict();
            target.FirstName = input.FirstName.Trim();
            target.LastName = input.LastName.Trim();
            target.Email = input.Email.Trim();
            target.UserName = input.UserName;
            target.UserType = role;
            target.IsActive = input.IsActive;
            if (create)
            {
                var password = input.Password;
                if (password is not { Length: >= 8 and <= 128 } || !password.Any(char.IsUpper) ||
                    !password.Any(char.IsLower) || !password.Any(char.IsDigit) || password.All(char.IsLetterOrDigit))
                    return BadRequest();
                target.PasswordHash = new Microsoft.AspNetCore.Identity.PasswordHasher<User>().HashPassword(target, password);
                db.Users.Add(target);
            }
        }
        db.UserHistories.Add(new UserHistory { CreatedByUserId = Actor, CreationDate = DateTime.UtcNow,
            ModelName = create ? "createUser" : "editUser", Details = target.UserName! });
        await db.SaveChangesAsync();
        if (rights.Contains("assign")) await access.Replace(Actor, target.Id, input.Grants);
        await tx.CommitAsync();
        return NoContent();
    }
}
