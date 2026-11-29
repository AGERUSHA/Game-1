using System.ComponentModel.DataAnnotations;

namespace Game1.Models;

// ------------------------------------------------------------------
// Game zone history. A round starts on the server (StartedAt is the server's clock) and is
// finished once; XP for it is computed on the server (Services/GameService.cs), never taken from the client.
// ------------------------------------------------------------------

/// <summary>One round of one game.</summary>
public class GameSession
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public User User { get; set; } = null!;
    /// <summary>Catalog id: kodl, bughunt, sqldet… (Services/GameCatalog.cs)</summary>
    [MaxLength(30)] public string GameId { get; set; } = "";
    /// <summary>Mode or difficulty chosen on the intro screen (daily, marathon, easy…).</summary>
    [MaxLength(30)] public string Mode { get; set; } = "";
    public DateTime StartedAt { get; set; } = DateTime.UtcNow;
    public DateTime? FinishedAt { get; set; }
    /// <summary>Measured by the server: FinishedAt − StartedAt.</summary>
    public int DurationSec { get; set; }
    public int Score { get; set; }
    /// <summary>0–3</summary>
    public int Stars { get; set; }
    public bool Win { get; set; }
    public bool Perfect { get; set; }
    /// <summary>Questions / steps answered and how many were right (from DetailsJson).</summary>
    public int Steps { get; set; }
    public int Correct { get; set; }
    public int XpAwarded { get; set; }
    public bool IsGameOfDay { get; set; }
    [MaxLength(20)] public string ClientVersion { get; set; } = "";
    /// <summary>Steps of the round for the review: [{q, answer, right, ok, explain, ms}].</summary>
    public string? DetailsJson { get; set; }
    /// <summary>Set when the anti-cheat checks rejected the result (no XP paid).</summary>
    [MaxLength(60)] public string? Flag { get; set; }
}

/// <summary>Per user and game totals, kept up to date on every finished round (fast reads for hub cards and profiles).</summary>
public class GameStat
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public User User { get; set; } = null!;
    [MaxLength(30)] public string GameId { get; set; } = "";
    public int Plays { get; set; }
    public int Wins { get; set; }
    public int BestScore { get; set; }
    public int BestStars { get; set; }
    public int TotalXp { get; set; }
    public int TotalSeconds { get; set; }
    public DateTime LastPlayedAt { get; set; } = DateTime.UtcNow;
}

/// <summary>"Let me know when it's out" on a coming-soon game; the student is notified once the game becomes playable.</summary>
public class GameWaitlist
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public User User { get; set; } = null!;
    [MaxLength(30)] public string GameId { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? NotifiedAt { get; set; }
}
