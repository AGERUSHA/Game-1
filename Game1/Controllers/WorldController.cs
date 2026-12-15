using System.Security.Claims;
using Game1.Data;
using Game1.Models;
using Game1.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

namespace Game1.Controllers;

/// <summary>
/// "Edu AI Digital World": the game dashboard, Game Arena, Programming zone and Rewards (Coins shop, inventory, journal).
/// Built over the existing games, island, tournaments and XP; all rewards are decided on the server.
/// </summary>
[Authorize(Roles = "student,admin")]
public class WorldController(AppDbContext db, WorldService world, WalletService wallet, IslandService island, Progression progression,
    GameCatalog catalog, GameService games, FriendService friends, LangService L, ILogger<WorldController> log) : Controller
{
    private int MyId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    /// <summary>Cup and championship prizes are paid lazily; a failure here must never break the page.</summary>
    private async Task SettleAsync()
    {
        try { await world.SettleAsync(); }
        catch (Exception ex) { log.LogError(ex, "World prizes could not be settled"); }
    }

    public record DashboardModel(User Me, Progression.Snapshot Xp, IslandService.State Island, int Coins, WalletService.Look Look,
        List<WorldService.Mission> Missions, GameInfo Continue, WorldService.NextTournament? Tournament,
        List<WorldService.Row> Cup, int CupTriesUsed, List<WorldService.Row> Weekly, GameInfo GameOfDay,
        GameSession? KodlToday, List<FriendService.Person> Friends);

    [HttpGet("/World")]
    public async Task<IActionResult> Index()
    {
        await SettleAsync();
        var me = await db.Users.AsNoTracking().FirstAsync(u => u.Id == MyId);
        var cont = catalog.Find(await world.ContinueGameAsync(MyId)) ?? catalog.Find(Match3.GameId)!;
        return View(new DashboardModel(me, await progression.SnapshotAsync(MyId), await island.StateAsync(MyId), await wallet.BalanceAsync(MyId),
            await wallet.LookAsync(MyId), await world.MissionsAsync(MyId), cont, await world.NextTournamentAsync(),
            await world.CupTableAsync(Progression.Today, 5), await world.CupTriesUsedAsync(MyId), await world.WeeklyTableAsync(Progression.WeekStart, 5),
            catalog.GameOfDay(), await games.TodayRoundAsync(MyId, "kodl", "daily"), (await friends.OverviewAsync(MyId)).Friends));
    }

    /// <summary>The daily chest (WalletService.OpenChestAsync): Coins decided on the server, once a day.</summary>
    [HttpPost("/World/Chest"), ValidateAntiForgeryToken, EnableRateLimiting("games")]
    public async Task<IActionResult> Chest()
    {
        var (error, rarity, coins) = await wallet.OpenChestAsync(MyId);
        if (error == null) TempData["Success"] = L.T($"Сундук открыт: {ChestName(rarity)} · +{coins} Coins", $"Сандық ашылды: {ChestName(rarity)} · +{coins} Coins", $"Chest opened: {ChestName(rarity)} · +{coins} Coins");
        else TempData["Error"] = error == "play"
            ? L.T("Сначала сыграйте сегодня хотя бы одну игру.", "Алдымен бүгін кемінде бір ойын ойнаңыз.", "Play at least one game today first.")
            : L.T("Сегодняшний сундук уже открыт. Новый — завтра.", "Бүгінгі сандық ашылған. Жаңасы — ертең.", "Today's chest is already open. A new one tomorrow.");
        return Redirect("/World#chest");
    }

    public string ChestName(string rarity) => rarity switch
    {
        "rare" => L.T("редкий", "сирек", "rare"), "epic" => L.T("эпический", "эпикалық", "epic"),
        "legendary" => L.T("легендарный", "аңыздық", "legendary"), _ => L.T("обычный", "қарапайым", "common"),
    };

    [HttpPost("/World/Claim"), ValidateAntiForgeryToken, EnableRateLimiting("games")]
    public async Task<IActionResult> Claim(string key)
    {
        var (coins, error) = await world.ClaimAsync(MyId, key ?? "");
        if (error == null) TempData["Success"] = L.T($"Награда получена: +{coins} Coins", $"Марапат алынды: +{coins} Coins", $"Reward claimed: +{coins} Coins");
        else TempData["Error"] = error switch
        {
            "not-done" => L.T("Сначала выполните задание.", "Алдымен тапсырманы орындаңыз.", "Finish the mission first."),
            "claimed" => L.T("Эта награда уже получена.", "Бұл марапат алынған.", "This reward was already claimed."),
            _ => L.T("Такого задания нет.", "Мұндай тапсырма жоқ.", "No such mission."),
        };
        return Redirect("/World#missions");
    }

    // ------------------------------------------------------------------ Game Arena and Programming zone

    public record ArenaModel(List<GameInfo> Solo, List<PartyGameInfo> Friends, List<PartyGameInfo> Teams, List<GameInfo> Code,
        Dictionary<string, GameStat> Stats, List<WorldService.Row> Cup, int CupTriesUsed, List<GameCourses.Course> Courses, List<GameInfo> All);

    /// <summary>One game card of the arena: cover in the category colour, rarity frame by difficulty, mode icons.</summary>
    /// <param name="Tier">0 common · 1 rare · 2 epic · 3 legendary (from the game's difficulty)</param>
    /// <param name="Modes">any of solo, duel, team, friends, voice</param>
    public record ArenaCard(string Href, string Icon, string Title, string Text, string Cat, int Tier, string[] Modes,
        string Players, string Minutes, string? Skill, int? XpUpTo, int? Best, int Stars, bool Room);

    [HttpGet("/Arena")]
    public async Task<IActionResult> Arena()
    {
        await SettleAsync();
        var all = catalog.All();
        return View(new ArenaModel(
            all.Where(g => !WorldService.CodeGames.Contains(g.Id)).ToList(),
            PartyCatalog.All.Where(g => !g.Teams).ToList(),
            PartyCatalog.All.Where(g => g.Teams).ToList(),
            all.Where(g => WorldService.CodeGames.Contains(g.Id)).ToList(),
            await games.StatsAsync(MyId), await world.CupTableAsync(Progression.Today, 10), await world.CupTriesUsedAsync(MyId),
            await GameCourses.PublishedAsync(db), all));
    }

    public record CodeModel(List<GameInfo> Games, Dictionary<string, GameStat> Stats, int SolvedToday);

    [HttpGet("/Code")]
    public async Task<IActionResult> Code()
    {
        var dayStart = Progression.DayStartUtc(Progression.Today);
        var solved = await db.GameSessions.CountAsync(x => x.UserId == MyId && x.FinishedAt >= dayStart && x.Flag == null
            && WorldService.CodeGames.Contains(x.GameId) && (x.Win || x.Correct > 0));
        // Order of the zone: the four core mini-games first, then the rest of the coding games
        var order = new[] { "robot", "bughunt", "puzzle", "cyberlock", "algorace" };
        var list = WorldService.CodeGames.Select(catalog.Find).OfType<GameInfo>()
            .OrderBy(g => Array.IndexOf(order, g.Id) is var i && i >= 0 ? i : 99).ToList();
        return View(new CodeModel(list, await games.StatsAsync(MyId), solved));
    }

    // ------------------------------------------------------------------ Rewards: shop, inventory, journal

    public record RewardsModel(int Coins, int Stars, int Xp, int Level, List<InventoryItem> Owned, WalletService.Look Look,
        List<CoinTx> History, int Achievements, int WeeklyWins);

    [HttpGet("/Rewards")]
    public async Task<IActionResult> Rewards()
    {
        await SettleAsync();
        var snap = await progression.SnapshotAsync(MyId);
        return View(new RewardsModel(await wallet.BalanceAsync(MyId), (await island.StateAsync(MyId)).Balance, snap.Earned, snap.Level,
            await wallet.InventoryAsync(MyId), await wallet.LookAsync(MyId), await wallet.HistoryAsync(MyId, 40),
            await db.UserAchievements.CountAsync(x => x.UserId == MyId), await world.WeeklyWinsAsync(MyId)));
    }

    [HttpPost("/Rewards/Buy"), ValidateAntiForgeryToken, EnableRateLimiting("games")]
    public async Task<IActionResult> Buy(string key)
    {
        var error = await wallet.BuyAsync(MyId, key ?? "");
        if (error == null) TempData["Success"] = L.T("Покупка совершена — предмет уже надет!", "Сатып алынды — зат киілді!", "Bought — it's already on!");
        else TempData["Error"] = error switch
        {
            "coins" => L.T("Не хватает Coins — играйте и выполняйте задания дня.", "Coins жетпейді — ойнаңыз және күн тапсырмаларын орындаңыз.", "Not enough Coins — play and do today's missions."),
            "owned" => L.T("Этот предмет у вас уже есть.", "Бұл зат сізде бар.", "You already own this item."),
            _ => L.T("Такого предмета нет.", "Мұндай зат жоқ.", "No such item."),
        };
        return Redirect("/Rewards#shop");
    }

    [HttpPost("/Rewards/Toggle"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Toggle(string key)
    {
        await wallet.ToggleAsync(MyId, key ?? "");
        return Redirect("/Rewards#inventory");
    }
}
