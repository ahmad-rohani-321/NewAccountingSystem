using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NewAccountingSystem.Server.Data;
using NewAccountingSystem.Server.Models.Identity;
using NewAccountingSystem.Server.Models.Settings;

namespace NewAccountingSystem.Server.Controllers;

[ApiController, Authorize, AutoValidateAntiforgeryToken]
[Route("api/currencies")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class CurrenciesController(ApplicationDbContext db) : ControllerBase
{
    public record Input(string? Name, string? Symbol);
    public record Price(int Id, decimal Main, decimal Sub);
    public record Batch(int MainId, Price[]? Prices);
    private string Actor => User.FindFirstValue(ClaimTypes.NameIdentifier)!;
    private static string Number(decimal value) => value.ToString(CultureInfo.InvariantCulture);

    // A quote is a snapshot. Keep previous rows for historical transactions.
    private IQueryable<CurrencyExchange> Latest() => db.CurrencyExchanges
        .Where(e => !db.CurrencyExchanges.Any(other => other.SubCurrencyID == e.SubCurrencyID && other.ID > e.ID));

    [HttpGet]
    public async Task<IActionResult> List(CancellationToken ct)
    {
        var rows = await (from c in db.Currencies.AsNoTracking()
                          join quote in Latest() on c.ID equals quote.SubCurrencyID into quotes
                          from q in quotes.DefaultIfEmpty()
                          orderby c.ID
                          select new { c.ID, name = c.CurrencyName, symbol = c.CurrencySymbole,
                              active = c.IsActive, primary = c.IsMainCurrency,
                              main = (decimal?)q.MainCurrencyAmount ?? 1m,
                              sub = (decimal?)q.SubCurrencyAmount ?? 1m,
                              rate = (decimal?)q.CurrencyExchangeRate ?? 1m }).ToListAsync(ct);
        return Ok(rows.Select(x => new { x.ID, x.name, x.symbol, x.active, x.primary,
            main = Number(x.main), sub = Number(x.sub), rate = Number(x.rate) }));
    }

    [HttpGet("{id:int}/rate")]
    public async Task<IActionResult> Rate(int id, CancellationToken ct)
    {
        if (!await db.Currencies.AnyAsync(c => c.ID == id, ct)) return NotFound();
        var q = await Latest().SingleOrDefaultAsync(x => x.SubCurrencyID == id, ct);
        return Ok(new { exchangeId = q?.ID ?? 0, main = Number(q?.MainCurrencyAmount ?? 1),
            sub = Number(q?.SubCurrencyAmount ?? 1), rate = Number(q?.CurrencyExchangeRate ?? 1) });
    }

    [HttpGet("convert")]
    public async Task<IActionResult> ConvertAmount(int from, int to, decimal amount, CancellationToken ct)
    {
        var ids = new[] { from, to }.Distinct().ToArray();
        var rates = await (from c in db.Currencies
                           where c.IsActive && ids.Contains(c.ID)
                           join quote in Latest() on c.ID equals quote.SubCurrencyID into quotes
                           from q in quotes.DefaultIfEmpty()
                           select new { c.ID, rate = (decimal?)q.CurrencyExchangeRate ?? 1m })
            .ToDictionaryAsync(x => x.ID, x => x.rate, ct);
        if (rates.Count != ids.Length) return BadRequest(new { error = "currencyChanged" });
        try
        {
            var ratio = rates[from] / rates[to];
            return Ok(new { result = Number(Math.Round(amount / ratio, 3)) });
        }
        catch (ArithmeticException) { return BadRequest(new { error = "rateRule" }); }
    }

    [HttpPost]
    [HttpPut("{id:int}")]
    public async Task<IActionResult> Save(Input input, CancellationToken ct, [FromRoute] int? id = null)
    {
        if (!AccountsController.Finance(User)) return Forbid();
        var name = input.Name?.Trim();
        var symbol = input.Symbol?.Trim();
        if (name is not { Length: >= 4 }) return BadRequest(new { error = "currencyNameRule" });
        if (symbol is not { Length: >= 2 }) return BadRequest(new { error = "symbolRule" });
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var item = id == null ? new Currency { CreatedByUserId = Actor, CreationDate = DateTime.UtcNow,
            IsActive = true, IsMainCurrency = false } : await db.Currencies.FindAsync([id.Value], ct);
        if (item == null) return NotFound();
        var others = db.Currencies.Where(c => c.ID != item.ID);
        if (await others.AnyAsync(c => c.CurrencyName == name, ct))
            return Conflict(new { error = "currencyNameTaken" });
        if (await others.AnyAsync(c => c.CurrencySymbole == symbol, ct))
            return Conflict(new { error = "symbolTaken" });
        item.CurrencyName = name;
        item.CurrencySymbole = symbol;
        if (id == null) db.Currencies.Add(item);
        return await Commit(id == null ? "addCurrency" : "editCurrency", name, ct);
    }

    [HttpPost("{id:int}/{actionName}")]
    public async Task<IActionResult> Change(int id, string actionName, CancellationToken ct)
    {
        if (!AccountsController.Finance(User)) return Forbid();
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var item = await db.Currencies.FindAsync([id], ct);
        if (item == null) return NotFound();
        switch (actionName)
        {
            case "activate": item.IsActive = true; break;
            case "deactivate": item.IsActive = false; break;
            case "makeMain":
                if (!item.IsActive) return BadRequest(new { error = "inactive" });
                foreach (var previous in await db.Currencies.Where(c => c.IsMainCurrency).ToListAsync(ct))
                    previous.IsMainCurrency = false;
                item.IsMainCurrency = true;
                break;
            default: return NotFound();
        }
        return await Commit(actionName, item.CurrencyName!, ct);
    }

    [HttpPost("rates")]
    public async Task<IActionResult> Rates(Batch batch, CancellationToken ct)
    {
        if (!AccountsController.Finance(User)) return Forbid();
        if (batch.Prices is not { Length: > 0 } prices ||
            prices.Any(p => p == null || p.Main == 0 || p.Sub == 0 || p.Id <= 0))
            return BadRequest(new { error = "rateRule" });
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var main = await db.Currencies.FirstOrDefaultAsync(c => c.IsMainCurrency, ct);
        if (main == null) return BadRequest(new { error = "chooseMain" });
        var active = await db.Currencies.Where(c => c.IsActive).Select(c => c.ID).ToListAsync(ct);
        if (main.ID != batch.MainId || !active.Order().SequenceEqual(prices.Select(p => p.Id).Order()))
            return Conflict(new { error = "currencyChanged" });
        var now = DateTime.UtcNow;
        foreach (var p in prices)
        {
            decimal rate;
            try { rate = p.Sub / p.Main; }
            catch (OverflowException) { return BadRequest(new { error = "rateRule" }); }
            db.CurrencyExchanges.Add(new CurrencyExchange
            {
                MainCurrencyID = main.ID, SubCurrencyID = p.Id, MainCurrencyAmount = p.Main,
                SubCurrencyAmount = p.Sub, CurrencyExchangeRate = rate, CreationDate = now, CreatedByUserId = Actor
            });
        }
        return await Commit("exchangeRates", main.CurrencyName!, ct);
    }

    private async Task<IActionResult> Commit(string action, string details, CancellationToken ct)
    {
        db.UserHistories.Add(new UserHistory { CreatedByUserId = Actor, CreationDate = DateTime.UtcNow,
            ModelName = action, Details = details });
        await db.SaveChangesAsync(ct);
        await db.Database.CommitTransactionAsync(ct);
        return NoContent();
    }
}
