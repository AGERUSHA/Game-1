namespace Game1.Services;

/// <summary>
/// Levels of games and the XP formula of a round (GAMES_HEROES_PROMPT.md, section 5). Pure functions — no database —
/// so every rule is covered by tests; <see cref="GameService"/> reads the day's history and calls <see cref="Compute"/>.
///
///   XP = level XP × share earned (base / MaxXp) × mode (easy ×1, normal ×1.5, hard ×2) + win bonus of the level
///        → game of the day ×2 → repeats today (rounds 1–3 100 %, 4–5 50 %, then 20 %) → daily cap
///        → the first win of the day in a 🔥 or 👑 game adds +50 above the cap (once a day).
/// </summary>
public static class GameXp
{
    public record Level(int Id, string Icon, int Cap, int WinBonus);

    public static readonly Level[] Levels =
    [
        new(1, "🌱", 40, 10),
        new(2, "⭐", 80, 25),
        new(3, "🔥", 140, 50),
        new(4, "👑", 220, 100),
    ];

    public static Level Of(int difficulty) => Levels[Math.Clamp(difficulty, 1, Levels.Length) - 1];

    /// <summary>Bonus above the daily cap for the first win of the day in a hard (🔥) or master (👑) game.</summary>
    public const int HardWinBonus = 50;
    public const int HardLevel = 3;

    public static readonly string[] Modes = ["easy", "normal", "hard"];

    /// <summary>The play mode chosen on the intro screen ("lvl-hard" among the other options of the round); easy when absent.</summary>
    public static string ModeOf(string? roundMode)
    {
        foreach (var part in (roundMode ?? "").Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
            if (part.StartsWith("lvl-") && Modes.Contains(part[4..])) return part[4..];
        return "easy";
    }

    public static double Multiplier(string mode) => mode switch { "hard" => 2.0, "normal" => 1.5, _ => 1.0 };

    public record Input(
        int Base, int MaxXp, int Difficulty, string Mode, bool Win, bool GameOfDay,
        /// <summary>This round's number among today's rounds of the same game (1 = first).</summary>
        int PlaysToday,
        /// <summary>XP from games today that counts towards the cap (the above-cap bonus excluded).</summary>
        int CappedXpToday,
        int DailyCap,
        /// <summary>True when the above-cap bonus was already given today.</summary>
        bool HardBonusGivenToday);

    public enum LineKind { Level, Mode, Win, GameOfDay, Repeat, Cap, HardBonus }
    public record Line(LineKind Kind, int Value, double Factor = 0);
    public record Result(int Total, List<Line> Lines, bool Capped, bool HardBonus);

    public static Result Compute(Input i)
    {
        var level = Of(i.Difficulty);
        var share = i.MaxXp <= 0 ? 0 : Math.Clamp((double)i.Base / i.MaxXp, 0, 1);
        var lines = new List<Line>();

        var levelXp = (int)Math.Round(level.Cap * share);
        lines.Add(new(LineKind.Level, levelXp));
        var total = levelXp;

        var mul = Multiplier(i.Mode);
        if (mul > 1 && levelXp > 0)
        {
            var add = (int)Math.Round(levelXp * mul) - levelXp;
            total += add; lines.Add(new(LineKind.Mode, add, mul));
        }
        // A win that earned nothing is not a win worth paying for
        if (i.Win && levelXp > 0) { total += level.WinBonus; lines.Add(new(LineKind.Win, level.WinBonus)); }

        if (i.GameOfDay && total > 0) { lines.Add(new(LineKind.GameOfDay, total, 2)); total *= 2; }

        var factor = i.PlaysToday <= 3 ? 1.0 : i.PlaysToday <= 5 ? .5 : .2;   // repeats count less — learn, don't farm
        if (factor < 1 && total > 0)
        {
            var cut = total - (int)Math.Round(total * factor);
            total -= cut; lines.Add(new(LineKind.Repeat, -cut, factor));
        }

        var room = Math.Max(0, i.DailyCap - i.CappedXpToday);
        var capped = false;
        if (total > room) { lines.Add(new(LineKind.Cap, room - total)); total = room; capped = true; }

        var bonus = i.Win && levelXp > 0 && level.Id >= HardLevel && !i.HardBonusGivenToday;
        if (bonus) { total += HardWinBonus; lines.Add(new(LineKind.HardBonus, HardWinBonus)); }

        return new(total, lines, capped, bonus);
    }
}
