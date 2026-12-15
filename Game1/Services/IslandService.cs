using Game1.Data;
using Game1.Models;
using Microsoft.EntityFrameworkCore;

namespace Game1.Services;

/// <summary>
/// "Island life": every player restores their own island with Stars.
///
/// Stars are not a stored balance that could drift or be edited: they are computed from the server's own records.
///   earned = stars of every match-3 round the server replayed and won (Match3.cs), at most <see cref="DailyStars"/> a day;
///   spent  = sum of <see cref="IslandStep.Cost"/>.
/// A purchase runs in a serializable transaction and (UserId, LocationId, Stage) is unique, so two clicks or two tabs
/// can't buy the same step twice or spend below zero. Each step pays a little XP, a finished location more —
/// with idempotency keys, so a retry never pays twice.
/// </summary>
public class IslandService(AppDbContext db, Progression progression, LangService L, WalletService wallet)
{
    public const int DailyStars = 15, StepXp = 10, LocationXp = 100;

    public record Step(string Ru, string Kk, string En, int Cost);
    public record Location(string Id, string Icon, string Ru, string Kk, string En, string[] Art, Step[] Steps);

    /// <summary>Six places, four steps each (48 Stars for the whole island). Art[stage] is what the place looks like.</summary>
    public static readonly Location[] Locations =
    [
        new("house", "home", "Главный дом", "Басты үй", "Main house", ["🏚️", "🛖", "🏠", "🏡", "🏰"],
        [
            new("Расчистить вход", "Кіреберісті тазалау", "Clear the entrance", 1),
            new("Починить крышу", "Шатырды жөндеу", "Fix the roof", 2),
            new("Покрасить стены", "Қабырғаларды бояу", "Paint the walls", 2),
            new("Украсить дом", "Үйді безендіру", "Decorate the house", 3),
        ]),
        new("garden", "flower-2", "Цветочный сад", "Гүл бағы", "Flower garden", ["🥀", "🌱", "🌿", "🌷", "🌸"],
        [
            new("Убрать сорняки", "Арамшөпті жұлу", "Pull the weeds", 1),
            new("Проложить дорожку", "Соқпақ салу", "Lay a path", 2),
            new("Посадить цветы", "Гүл отырғызу", "Plant flowers", 2),
            new("Поставить фонтан", "Фонтан орнату", "Build a fountain", 3),
        ]),
        new("pool", "waves", "Бассейн", "Бассейн", "Pool zone", ["🕳️", "🪣", "💧", "🏊", "🏖️"],
        [
            new("Вычистить чашу", "Тостағанды тазалау", "Clean the basin", 1),
            new("Налить воду", "Су құю", "Fill it with water", 2),
            new("Поставить шезлонги", "Шезлонг қою", "Set out sun loungers", 2),
            new("Построить горку", "Сырғанақ салу", "Build a water slide", 3),
        ]),
        new("cafe", "coffee", "Островное кафе", "Арал кафесі", "Island cafe", ["🪵", "🧱", "🏪", "☕", "🍰"],
        [
            new("Разобрать завал", "Үйіндіні тазалау", "Clear the rubble", 1),
            new("Построить стойку", "Сөре салу", "Build the counter", 2),
            new("Запустить кофемашину", "Кофе машинасын іске қосу", "Start the coffee machine", 2),
            new("Открыть террасу", "Терраса ашу", "Open the terrace", 3),
        ]),
        new("lab", "bot", "Лаборатория роботов", "Робот зертханасы", "Robot lab", ["🔒", "📦", "🔧", "🤖", "🚀"],
        [
            new("Открыть замок", "Құлыпты ашу", "Open the lock", 1),
            new("Подключить ток", "Тоқ қосу", "Connect the power", 2),
            new("Собрать робота", "Робот құрастыру", "Build a robot", 2),
            new("Запустить ракету", "Зымыран ұшыру", "Launch a rocket", 3),
        ]),
        new("harbor", "anchor", "Гавань", "Айлақ", "Harbor", ["🪨", "⚓", "🛶", "⛵", "🚢"],
        [
            new("Убрать камни", "Тастарды алу", "Clear the rocks", 1),
            new("Построить причал", "Айлақ салу", "Build a pier", 2),
            new("Спустить лодку", "Қайық түсіру", "Launch a boat", 2),
            new("Встретить корабль", "Кемені қарсы алу", "Welcome a ship", 3),
        ]),
    ];

    public static int TotalCost => Locations.Sum(l => l.Steps.Sum(s => s.Cost));

    public record LocationState(Location Info, int Stage, bool Unlocked, Step? Next);
    public record State(int Earned, int Spent, int Balance, int EarnedToday, List<LocationState> Places, int Percent, int Wins);

    /// <summary>Stars earned: won, unflagged match-3 rounds, summed per local day with the daily cap.</summary>
    public async Task<(int Total, int Today, int Wins)> EarnedAsync(int userId)
    {
        var rows = await db.GameSessions.AsNoTracking()
            .Where(x => x.UserId == userId && x.GameId == Match3.GameId && x.Win && x.Flag == null && x.FinishedAt != null && x.Stars > 0)
            .Select(x => new { x.FinishedAt, x.Stars }).ToListAsync();
        var byDay = rows.GroupBy(x => DateOnly.FromDateTime(x.FinishedAt!.Value.ToLocalTime()))
            .ToDictionary(g => g.Key, g => Math.Min(DailyStars, g.Sum(x => x.Stars)));
        return (byDay.Values.Sum(), byDay.GetValueOrDefault(Progression.Today), rows.Count);
    }

    public async Task<State> StateAsync(int userId)
    {
        var (earned, today, wins) = await EarnedAsync(userId);
        var steps = await db.IslandSteps.AsNoTracking().Where(x => x.UserId == userId).ToListAsync();
        var spent = steps.Sum(x => x.Cost);
        var places = new List<LocationState>();
        for (var i = 0; i < Locations.Length; i++)
        {
            var l = Locations[i];
            var stage = steps.Count(x => x.LocationId == l.Id);
            // the first place is open; each next one opens when the previous one reached stage 2
            var unlocked = i == 0 || steps.Count(x => x.LocationId == Locations[i - 1].Id) >= 2;
            places.Add(new(l, stage, unlocked, stage < l.Steps.Length ? l.Steps[stage] : null));
        }
        var done = steps.Sum(x => x.Cost);
        return new(earned, spent, Math.Max(0, earned - spent), today, places, (int)Math.Round(100.0 * done / TotalCost), wins);
    }

    public record RestoreResult(bool Ok, string? Error, int Stage = 0, int Balance = 0, int Xp = 0, bool LocationDone = false);

    /// <summary>Buys the next step of a place. Errors: "unknown", "locked", "done", "stars".</summary>
    public async Task<RestoreResult> RestoreAsync(int userId, string locationId)
    {
        var idx = Array.FindIndex(Locations, l => l.Id == locationId);
        if (idx < 0) return new(false, "unknown");
        var loc = Locations[idx];

        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
        var state = await StateAsync(userId);
        var place = state.Places[idx];
        if (!place.Unlocked) return new(false, "locked");
        if (place.Next is not { } next) return new(false, "done");
        if (state.Balance < next.Cost) return new(false, "stars", place.Stage, state.Balance);

        db.IslandSteps.Add(new IslandStep { UserId = userId, LocationId = loc.Id, Stage = place.Stage + 1, Cost = next.Cost });
        try { await db.SaveChangesAsync(); }
        catch (DbUpdateException) { return new(false, "done"); }   // the same step bought a moment ago in another tab
        await tx.CommitAsync();

        var stage = place.Stage + 1;
        var xp = await progression.AwardAsync(userId, StepXp, "island", L.T(loc.Ru, loc.Kk, loc.En), $"island:{loc.Id}:{stage}");
        var finished = stage == loc.Steps.Length;
        if (finished) xp += await progression.AwardAsync(userId, LocationXp, "island", L.T(loc.Ru, loc.Kk, loc.En), $"island:{loc.Id}:done");
        await wallet.EarnAsync(userId, WalletService.IslandStepCoins, "island", L.T(loc.Ru, loc.Kk, loc.En), $"island:{loc.Id}:{stage}");
        return new(true, null, stage, state.Balance - next.Cost, xp, finished);
    }
}
