using System.Security.Claims;
using Game1.Data;
using Game1.Models;
using Game1.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Game1.Controllers;

/// <summary>
/// Admin → Economy and game analytics of the digital world: the Coins journal, manual corrections with a reason
/// (audited), the shop and island catalog, and activity: active players, popular games, Match-3 levels, tournaments.
/// </summary>
[Authorize(Roles = "admin")]
public class EconomyController(AppDbContext db, WalletService wallet, WorldService world, GameCatalog catalog, AuditLog audit, LangService L) : Controller
{
    private int MyId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    public record TxRow(CoinTx Tx, string User, string? Actor);
    public record GameRow(string Id, string Title, int Rounds, int Players, int Wins, int Flagged);
    public record PageModel(int InCirculation, int EarnedToday, int SpentTotal, int Holders, List<TxRow> Journal, string? Filter,
        int Active7, int Active1, List<GameRow> Games, Dictionary<int, int> Match3Levels, int Tournaments, int TournamentPlayers,
        int PartyMatches7, int Flagged7, Dictionary<string, int> ShopSold, List<WorldService.Row> Cup, List<WorldService.Row> Weekly);

    [HttpGet("/Admin/Economy")]
    public async Task<IActionResult> Index(string? q)
    {
        await world.SettleAsync();
        var dayStart = Progression.DayStartUtc(Progression.Today);
        var week = DateTime.UtcNow.AddDays(-7);

        var journal = db.CoinTxs.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(q)) journal = journal.Where(x => x.User.Email.Contains(q) || x.User.LastName.Contains(q) || x.User.FirstName.Contains(q));
        var lines = await journal.OrderByDescending(x => x.Id).Take(100)
            .Select(x => new { Tx = x, Name = x.User.FirstName + " " + x.User.LastName + " · " + x.User.Email }).ToListAsync();
        var actorIds = lines.Where(x => x.Tx.ActorId != null).Select(x => x.Tx.ActorId!.Value).Distinct().ToList();
        var actors = await db.Users.Where(u => actorIds.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.Email);

        var rounds = await db.GameSessions.AsNoTracking().Where(x => x.FinishedAt >= week)
            .GroupBy(x => x.GameId)
            .Select(g => new { Id = g.Key, Rounds = g.Count(), Players = g.Select(x => x.UserId).Distinct().Count(), Wins = g.Count(x => x.Win && x.Flag == null), Flagged = g.Count(x => x.Flag != null) })
            .ToListAsync();
        var m3 = await db.GameSessions.AsNoTracking().Where(x => x.GameId == Match3.GameId && x.Win && x.Flag == null).Select(x => new { x.UserId, x.Mode }).ToListAsync();
        var m3Levels = m3.Select(x => (x.UserId, L: Match3.ParseMode(x.Mode)?.Level ?? 0)).Where(x => x.L > 0).Distinct()
            .GroupBy(x => x.L).OrderBy(g => g.Key).ToDictionary(g => g.Key, g => g.Count());
        var sold = await db.InventoryItems.AsNoTracking().GroupBy(x => x.ItemKey).Select(g => new { g.Key, N = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.N);

        var activeGames7 = db.GameSessions.Where(x => x.StartedAt >= week).Select(x => x.UserId);
        var activeXp7 = db.XpEvents.Where(x => x.CreatedAt >= week).Select(x => x.UserId);
        var activeGames1 = db.GameSessions.Where(x => x.StartedAt >= dayStart).Select(x => x.UserId);
        var activeXp1 = db.XpEvents.Where(x => x.CreatedAt >= dayStart).Select(x => x.UserId);

        return View(new PageModel(
            await db.CoinTxs.SumAsync(x => (int?)x.Amount) ?? 0,
            await db.CoinTxs.Where(x => x.CreatedAt >= dayStart && x.Amount > 0).SumAsync(x => (int?)x.Amount) ?? 0,
            -(await db.CoinTxs.Where(x => x.Amount < 0).SumAsync(x => (int?)x.Amount) ?? 0),
            await db.CoinTxs.Select(x => x.UserId).Distinct().CountAsync(),
            lines.Select(x => new TxRow(x.Tx, x.Name, x.Tx.ActorId is int a ? actors.GetValueOrDefault(a) : null)).ToList(), q,
            await activeGames7.Union(activeXp7).Distinct().CountAsync(),
            await activeGames1.Union(activeXp1).Distinct().CountAsync(),
            rounds.Select(r => new GameRow(r.Id, catalog.Find(r.Id)?.Title ?? r.Id, r.Rounds, r.Players, r.Wins, r.Flagged)).OrderByDescending(r => r.Rounds).ToList(),
            m3Levels,
            await db.Tournaments.CountAsync(), await db.TournamentEntries.CountAsync(),
            await db.PartyMatches.CountAsync(x => x.FinishedAt >= week),
            rounds.Sum(r => r.Flagged), sold,
            await world.CupTableAsync(Progression.Today, 10), await world.WeeklyTableAsync(Progression.WeekStart, 10)));
    }

    /// <summary>Manual Coins correction: only admins, a reason is required, the change goes to the journal and the audit log.</summary>
    [HttpPost("/Admin/Economy/Adjust"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Adjust(string? email, int amount, string? reason)
    {
        var user = await db.Users.FirstOrDefaultAsync(u => u.Email == (email ?? "").Trim());
        if (user == null) { TempData["Error"] = L.T("Пользователь с таким email не найден.", "Мұндай email-мен пайдаланушы табылмады.", "No user with that email."); return Redirect("/Admin/Economy"); }
        var error = await wallet.AdjustAsync(MyId, user.Id, amount, reason);
        if (error != null)
        {
            TempData["Error"] = error switch
            {
                "reason" => L.T("Укажите причину корректировки.", "Түзету себебін көрсетіңіз.", "Give a reason for the correction."),
                "balance" => L.T("Баланс не может стать отрицательным.", "Баланс теріс бола алмайды.", "The balance can't go below zero."),
                _ => L.T("Сумма должна быть от −100 000 до 100 000 и не 0.", "Сома −100 000 мен 100 000 аралығында және 0 емес болуы керек.", "The amount must be between −100,000 and 100,000 and not 0."),
            };
            return Redirect("/Admin/Economy");
        }
        await audit.LogAsync("economy", "coins.adjust", $"{user.Email}: {(amount > 0 ? "+" : "")}{amount} Coins — {reason}");
        TempData["Success"] = L.T("Корректировка сохранена и записана в журнал аудита.", "Түзету сақталып, аудит журналына жазылды.", "Correction saved and written to the audit log.");
        return Redirect($"/Admin/Economy?q={Uri.EscapeDataString(user.Email)}");
    }
}
