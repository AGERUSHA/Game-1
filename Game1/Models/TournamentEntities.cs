using System.ComponentModel.DataAnnotations;

namespace Game1.Models;

/// <summary>
/// A tournament of duels in a party game. Format: single (play-off with byes) | round (round robin).
/// Status: registration → running → finished.
/// </summary>
public class Tournament
{
    public int Id { get; set; }
    [MaxLength(120)] public string Title { get; set; } = "";
    [MaxLength(20)] public string GameId { get; set; } = "buzz";
    public int CourseId { get; set; }
    public CourseEntity Course { get; set; } = null!;
    [MaxLength(10)] public string Format { get; set; } = "single";
    [MaxLength(15)] public string Status { get; set; } = "registration";
    public int CreatedById { get; set; }
    /// <summary>Who may register: course students (null) or only these groups.</summary>
    public int? GroupId { get; set; }
    public int MaxPlayers { get; set; } = 16;
    public int PrizeXp { get; set; } = 100;
    /// <summary>Minutes a player has to show up for a ready match before a technical loss.</summary>
    public int NoShowMinutes { get; set; } = 10;
    public DateTime StartsAt { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? FinishedAt { get; set; }
    public int? WinnerId { get; set; }
    public List<TournamentEntry> Entries { get; set; } = [];
    public List<TournamentMatch> Matches { get; set; } = [];
}

public class TournamentEntry
{
    public int Id { get; set; }
    public int TournamentId { get; set; }
    public Tournament Tournament { get; set; } = null!;
    public int UserId { get; set; }
    public User User { get; set; } = null!;
    public int Seed { get; set; }
    public int Points { get; set; }
    public DateTime JoinedAt { get; set; } = DateTime.UtcNow;
}

/// <summary>Status: waiting (players not known yet) | ready | live | done. A null player with a known other one is a bye.</summary>
public class TournamentMatch
{
    public int Id { get; set; }
    public int TournamentId { get; set; }
    public Tournament Tournament { get; set; } = null!;
    public int Round { get; set; }
    public int Slot { get; set; }
    public int? PlayerA { get; set; }
    public int? PlayerB { get; set; }
    public int? WinnerId { get; set; }
    [MaxLength(10)] public string Status { get; set; } = "waiting";
    [MaxLength(6)] public string? RoomCode { get; set; }
    public int? PartyMatchId { get; set; }
    public bool Forfeit { get; set; }
    public DateTime? ReadyAt { get; set; }
    public DateTime? FinishedAt { get; set; }
}
