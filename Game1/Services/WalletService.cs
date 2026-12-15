using Game1.Data;
using Game1.Models;
using Microsoft.EntityFrameworkCore;

namespace Game1.Services;

/// <summary>
/// Coins of the "Digital world": earned by playing, spent on cosmetics only (pets, avatar frames, island decor), never on
/// an advantage. Every change is a line in the <see cref="CoinTx"/> journal; the balance is their sum. A reward is paid
/// once per RefKey (unique index), a purchase runs in a serializable transaction so the balance can't go below zero.
/// XP stays the separate, never-spent experience; Stars stay the island currency (IslandService).
/// </summary>
public class WalletService(AppDbContext db, LangService L)
{
    /// <summary>Most Coins game rounds can pay in one day (missions, cups and the championship come on top).</summary>
    public const int GameDailyCap = 100;

    /// <summary>Coins for a won round: 5 + 5 per star (5…20).</summary>
    public static int RoundCoins(bool win, int stars) => win ? 5 + 5 * Math.Clamp(stars, 0, 3) : 0;
    public const int IslandStepCoins = 5;

    /// <summary>Kind: pet (one at a time) | frame (one at a time) | decor (any number, shown on the island).</summary>
    public record ShopDef(string Key, string Kind, string Emoji, string Rarity, int Price, string Ru, string Kk, string En);

    public static readonly ShopDef[] Shop =
    [
        new("pet-cat", "pet", "🐈", "common", 60, "Котёнок Барсик", "Барсик мысығы", "Kitten Barsik"),
        new("pet-fox", "pet", "🦊", "rare", 150, "Лисёнок-кодер", "Кодер түлкі", "Coder fox"),
        new("pet-panda", "pet", "🐼", "rare", 180, "Панда-тестировщик", "Тестер панда", "Tester panda"),
        new("pet-owl", "pet", "🦉", "epic", 300, "Сова-архитектор", "Сәулетші үкі", "Architect owl"),
        new("pet-dragon", "pet", "🐉", "legendary", 600, "Дракон-сеньор", "Сеньор айдаһар", "Senior dragon"),
        new("frame-mint", "frame", "🟢", "common", 50, "Мятная рамка", "Жалбыз жиегі", "Mint frame"),
        new("frame-gold", "frame", "🟡", "rare", 200, "Золотая рамка", "Алтын жиек", "Gold frame"),
        new("frame-neon", "frame", "🟣", "epic", 350, "Неоновая рамка", "Неон жиек", "Neon frame"),
        new("frame-aurora", "frame", "🌈", "legendary", 700, "Рамка «Аврора»", "«Аврора» жиегі", "Aurora frame"),
        new("decor-palm", "decor", "🌴", "common", 40, "Пальма", "Пальма", "Palm tree"),
        new("decor-lantern", "decor", "🏮", "common", 50, "Фонарики", "Шамшырақтар", "Lanterns"),
        new("decor-tent", "decor", "⛺", "rare", 120, "Палатка", "Шатыр", "Tent"),
        new("decor-yurt", "decor", "🛖", "rare", 160, "Киіз үй", "Киіз үй", "Yurt"),
        new("decor-telescope", "decor", "🔭", "epic", 260, "Телескоп", "Телескоп", "Telescope"),
        new("decor-statue", "decor", "🗿", "epic", 320, "Статуя", "Мүсін", "Statue"),
        new("decor-castle", "decor", "🏯", "legendary", 650, "Замок", "Сарай", "Castle"),
    ];

    public static ShopDef? Find(string? key) => Shop.FirstOrDefault(s => s.Key == key);
    public string Name(ShopDef s) => L.T(s.Ru, s.Kk, s.En);
    public string RarityName(string r) => r switch
    {
        "rare" => L.T("Редкий", "Сирек", "Rare"),
        "epic" => L.T("Эпический", "Эпикалық", "Epic"),
        "legendary" => L.T("Легендарный", "Аңызға айналған", "Legendary"),
        _ => L.T("Обычный", "Қарапайым", "Common"),
    };

    // ------------------------------------------------------------------ balance and journal

    public async Task<int> BalanceAsync(int userId) =>
        await db.CoinTxs.Where(x => x.UserId == userId).SumAsync(x => (int?)x.Amount) ?? 0;

    public Task<List<CoinTx>> HistoryAsync(int userId, int take = 50) =>
        db.CoinTxs.AsNoTracking().Where(x => x.UserId == userId).OrderByDescending(x => x.Id).Take(take).ToListAsync();

    // ------------------------------------------------------------------ daily chest

    public record Chest(string Rarity, int Min, int Max, int Weight);
    /// <summary>Rarities of the daily chest: chance (out of 100) and Coins range.</summary>
    public static readonly Chest[] Chests =
    [
        new("common", 10, 20, 70), new("rare", 25, 40, 22), new("epic", 50, 80, 7), new("legendary", 120, 120, 1),
    ];

    /// <summary>Picks a chest for a roll 0..99 and the Coins in it for a second roll 0..1.</summary>
    public static (string Rarity, int Coins) RollChest(int roll, double amount)
    {
        var acc = 0;
        foreach (var c in Chests)
        {
            acc += c.Weight;
            if (roll < acc) return (c.Rarity, Math.Min(c.Max, c.Min + (int)Math.Floor(amount * (c.Max - c.Min + 1))));
        }
        return ("common", Chests[0].Min);
    }

    public static string ChestKey(DateOnly day) => $"chest:{day:yyyy-MM-dd}";

    /// <summary>
    /// The daily chest: opens once a day after at least one finished game round today. Errors: play, opened.
    /// The Coins are decided here, on the server; the RefKey makes a second opening (even in parallel) pay nothing.
    /// </summary>
    public async Task<(string? Error, string Rarity, int Coins)> OpenChestAsync(int userId)
    {
        var today = Progression.Today;
        var from = Progression.DayStartUtc(today);
        if (!await db.GameSessions.AnyAsync(s => s.UserId == userId && s.FinishedAt != null && s.FinishedAt >= from && s.Flag == null))
            return ("play", "", 0);
        if (await db.CoinTxs.AnyAsync(x => x.UserId == userId && x.RefKey == ChestKey(today))) return ("opened", "", 0);
        var (rarity, coins) = RollChest(Random.Shared.Next(100), Random.Shared.NextDouble());
        var paid = await EarnAsync(userId, coins, "chest", rarity, ChestKey(today));
        return paid == 0 ? ("opened", "", 0) : (null, rarity, paid);
    }

    /// <summary>Daily chest state for the world page: ready, play (no round yet today) or opened (with what was inside).</summary>
    public async Task<(string State, string? Rarity, int Coins)> ChestStateAsync(int userId)
    {
        var today = Progression.Today;
        var tx = await db.CoinTxs.AsNoTracking().FirstOrDefaultAsync(x => x.UserId == userId && x.RefKey == ChestKey(today));
        if (tx != null) return ("opened", tx.Title, tx.Amount);
        var from = Progression.DayStartUtc(today);
        var played = await db.GameSessions.AnyAsync(s => s.UserId == userId && s.FinishedAt != null && s.FinishedAt >= from && s.Flag == null);
        return (played ? "ready" : "play", null, 0);
    }

    /// <summary>Pays Coins once per <paramref name="refKey"/>. Returns the Coins actually added (0 if already paid).</summary>
    public async Task<int> EarnAsync(int userId, int amount, string kind, string title, string refKey)
    {
        if (amount <= 0 || await db.CoinTxs.AnyAsync(x => x.UserId == userId && x.RefKey == refKey)) return 0;
        var tx = new CoinTx { UserId = userId, Amount = amount, Kind = kind, Title = Cut(title, 200), RefKey = Cut(refKey, 120) };
        db.CoinTxs.Add(tx);
        try { await db.SaveChangesAsync(); }
        catch (DbUpdateException) { db.Entry(tx).State = EntityState.Detached; return 0; }   // paid a moment ago by a parallel request
        return amount;
    }

    /// <summary>Coins of a finished game round, within the daily cap of game Coins.</summary>
    public async Task<int> RewardRoundAsync(int userId, int sessionId, string gameId, bool win, int stars)
    {
        var want = RoundCoins(win, stars);
        if (want <= 0) return 0;
        var dayStart = Progression.DayStartUtc(Progression.Today);
        // the cap is read and the payment written in one serializable transaction: two rounds finished at the same
        // moment can't both see room under the cap
        try
        {
            await using var t = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
            var today = await db.CoinTxs.Where(x => x.UserId == userId && x.Kind == "game" && x.CreatedAt >= dayStart).SumAsync(x => (int?)x.Amount) ?? 0;
            var pay = Math.Min(want, GameDailyCap - today);
            var paid = pay <= 0 ? 0 : await EarnAsync(userId, pay, "game", gameId, $"game:{sessionId}");
            await t.CommitAsync();
            return paid;
        }
        catch (DbUpdateException) { return 0; }
        catch (InvalidOperationException) { return 0; }   // the transaction lost a conflict with a parallel payment
    }

    // ------------------------------------------------------------------ shop and inventory

    /// <summary>Buys an item. Errors: "unknown", "owned", "coins".</summary>
    public async Task<string?> BuyAsync(int userId, string key)
    {
        var item = Find(key);
        if (item == null) return "unknown";
        await using var t = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
        if (await db.InventoryItems.AnyAsync(x => x.UserId == userId && x.ItemKey == key)) return "owned";
        if (await BalanceAsync(userId) < item.Price) return "coins";
        // A new pet or frame is worn right away (and replaces the old one); decor goes straight onto the island
        if (item.Kind is "pet" or "frame") await UnequipKindAsync(userId, item.Kind);
        db.InventoryItems.Add(new InventoryItem { UserId = userId, ItemKey = key, Equipped = true });
        db.CoinTxs.Add(new CoinTx { UserId = userId, Amount = -item.Price, Kind = "shop", Title = Cut(Name(item), 200), RefKey = $"buy:{key}" });
        try { await db.SaveChangesAsync(); }
        catch (DbUpdateException) { return "owned"; }   // the same item bought a moment ago in another tab
        await t.CommitAsync();
        return null;
    }

    /// <summary>Wear / take off an owned item. A pet or frame replaces the one worn before.</summary>
    public async Task<bool> ToggleAsync(int userId, string key)
    {
        var item = Find(key);
        var owned = await db.InventoryItems.FirstOrDefaultAsync(x => x.UserId == userId && x.ItemKey == key);
        if (item == null || owned == null) return false;
        var on = !owned.Equipped;
        if (on && item.Kind is "pet" or "frame") await UnequipKindAsync(userId, item.Kind);
        owned.Equipped = on;
        await db.SaveChangesAsync();
        return true;
    }

    private async Task UnequipKindAsync(int userId, string kind)
    {
        var keys = Shop.Where(s => s.Kind == kind).Select(s => s.Key).ToList();
        foreach (var x in await db.InventoryItems.Where(x => x.UserId == userId && x.Equipped && keys.Contains(x.ItemKey)).ToListAsync())
            x.Equipped = false;
    }

    public record Look(ShopDef? Pet, ShopDef? Frame, List<ShopDef> Decor);

    /// <summary>What the player wears: shown on the world screen, the rewards page and the island.</summary>
    public async Task<Look> LookAsync(int userId)
    {
        var on = await db.InventoryItems.AsNoTracking().Where(x => x.UserId == userId && x.Equipped).Select(x => x.ItemKey).ToListAsync();
        var items = on.Select(Find).OfType<ShopDef>().ToList();
        return new(items.FirstOrDefault(i => i.Kind == "pet"), items.FirstOrDefault(i => i.Kind == "frame"), items.Where(i => i.Kind == "decor").ToList());
    }

    public Task<List<InventoryItem>> InventoryAsync(int userId) =>
        db.InventoryItems.AsNoTracking().Where(x => x.UserId == userId).OrderBy(x => x.CreatedAt).ToListAsync();

    // ------------------------------------------------------------------ admin

    /// <summary>Manual correction by an admin: a reason is required; the balance may not go below zero.</summary>
    public async Task<string?> AdjustAsync(int actorId, int userId, int amount, string? reason)
    {
        if (amount == 0 || Math.Abs(amount) > 100_000) return "amount";
        if (string.IsNullOrWhiteSpace(reason) || reason.Trim().Length < 3) return "reason";
        await using var t = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
        if (amount < 0 && await BalanceAsync(userId) + amount < 0) return "balance";
        db.CoinTxs.Add(new CoinTx
        {
            UserId = userId, Amount = amount, Kind = "admin", Title = Cut(reason.Trim(), 200), Reason = Cut(reason.Trim(), 300),
            ActorId = actorId, RefKey = $"admin:{Guid.NewGuid():N}",
        });
        await db.SaveChangesAsync();
        await t.CommitAsync();
        return null;
    }

    private static string Cut(string s, int max) => s.Length > max ? s[..max] : s;
}
