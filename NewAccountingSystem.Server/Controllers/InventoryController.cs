using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NewAccountingSystem.Server.Data;
using NewAccountingSystem.Server.Models;
using NewAccountingSystem.Server.Models.Identity;
using NewAccountingSystem.Server.Models.Inventory;

namespace NewAccountingSystem.Server.Controllers;

[ApiController, Authorize, AutoValidateAntiforgeryToken]
[Route("api/inventory/{section}")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class InventoryController(ApplicationDbContext db, PanelAccess access) : ControllerBase
{
    public record Input(string? Name, string? Description);
    internal static bool Manager(ClaimsPrincipal user) =>
        user.IsInRole(nameof(UserType.SuperAdmin)) || user.IsInRole(nameof(UserType.Admin)) ||
        user.IsInRole(nameof(UserType.WarehouseManager));

    private async Task<bool> Allowed(string section) =>
        section is "warehouses" or "categories" or "units" && (await access.For(User)).Contains(section);

    [HttpGet("active")]
    public async Task<IActionResult> Active(string section, CancellationToken ct)
    {
        if (!await Allowed(section)) return Forbid();
        return section switch
        {
            "warehouses" => Ok(await db.WareHouses.Where(x => x.IsActive).OrderBy(x => x.ID)
                .Select(x => new { x.ID, x.Name }).ToListAsync(ct)),
            "categories" => Ok(await db.Categories.Where(x => x.IsActive).OrderBy(x => x.ID)
                .Select(x => new { x.ID, x.Name, x.Description, x.IsActive }).ToListAsync(ct)),
            "units" => Ok(await db.Units.Where(x => x.IsActive).OrderBy(x => x.ID)
                .Select(x => new { x.ID, x.Name, x.Description, x.IsActive }).ToListAsync(ct)),
            _ => NotFound()
        };
    }

    [HttpPost]
    [HttpPut("{id:int}")]
    public Task<IActionResult> Save(string section, Input input, CancellationToken ct, [FromRoute] int? id = null)
        => Change(section, id, input, null, ct);

    [HttpPut("{id:int}/active")]
    public Task<IActionResult> SetActive(string section, int id, [FromBody] bool active, CancellationToken ct)
        => Change(section, id, null, active, ct);

    private async Task<IActionResult> Change(string section, int? id, Input? input, bool? active, CancellationToken ct)
    {
        if (!Manager(User) || !await Allowed(section)) return Forbid();
        if (id is <= 0) return BadRequest();
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        BaseEntity? entity = section switch
        {
            "warehouses" => id == null ? new WareHouse() : await db.WareHouses.FindAsync([id.Value], ct),
            "categories" => id == null ? new Category() : await db.Categories.FindAsync([id.Value], ct),
            "units" => id == null ? new Unit() : await db.Units.FindAsync([id.Value], ct),
            _ => null
        };
        if (entity == null) return NotFound();
        var actor = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var now = DateTime.UtcNow;
        if (id == null)
        {
            entity.CreationDate = now;
            entity.CreatedByUserId = actor;
            db.Add(entity);
        }

        var entry = db.Entry(entity);
        var name = entry.Property<string>("Name");
        string action;
        if (active.HasValue)
        {
            entry.Property<bool>("IsActive").CurrentValue = active.Value;
            action = active.Value ? "activate" : "deactivate";
        }
        else
        {
            var value = input?.Name;
            if (string.IsNullOrWhiteSpace(value)) return BadRequest(new { error = "inventoryNameRequired" });
            // The reference CreateUnit checks category names. UpdateUnit checks other units.
            var duplicate = section switch
            {
                "warehouses" => await db.WareHouses.AnyAsync(x => x.ID != entity.ID && x.Name == value, ct),
                "units" when id.HasValue => await db.Units.AnyAsync(x => x.ID != entity.ID && x.Name == value, ct),
                _ => await db.Categories.AnyAsync(x => x.ID != entity.ID && x.Name == value, ct)
            };
            if (duplicate) return Conflict(new { error = section == "units" && id == null
                ? "categoryNameConflict" : "inventoryDuplicate" });
            name.CurrentValue = value;
            entry.Property<string>("Description").CurrentValue = input!.Description ?? string.Empty;
            action = id == null ? "inventoryCreate" : "inventoryEdit";
        }
        db.UserHistories.Add(new UserHistory
        {
            ModelName = section + "." + action, Details = name.CurrentValue, CreationDate = now, CreatedByUserId = actor
        });
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return Ok(new { entity.ID });
    }
}
