using System.ComponentModel.DataAnnotations;

namespace Game1.Models;

// Real-time team / party games (Services/Party*): finished matches, their replays, the mistakes they reveal
// (fed into the teacher's misconception map), Glicko-2 ratings, voice / chat reports.

/// <summary>A finished match: who played, the final table and the replay (JSON) for review, spectators and analytics.</summary>
public class PartyMatch
{
    public int Id { get; set; }
    [MaxLength(20)] public string GameId { get; set; } = "";
    [MaxLength(6)] public string Code { get; set; } = "";
    public int? CourseId { get; set; }
    public CourseEntity? Course { get; set; }
    public int HostId { get; set; }
    /// <summary>[{userId, name, team, score, rank}]</summary>
    public string Results { get; set; } = "[]";
    /// <summary>[{t, kind, ...}] — every server decision of the match in order.</summary>
    public string Replay { get; set; } = "[]";
    [MaxLength(5)] public string Lang { get; set; } = "ru";
    public int? TournamentMatchId { get; set; }
    public DateTime StartedAt { get; set; }
    public DateTime FinishedAt { get; set; } = DateTime.UtcNow;
}

/// <summary>One wrong answer / believed fake in a match — what concepts the group confuses (teacher's misconception map).</summary>
public class PartyMistake
{
    public int Id { get; set; }
    public int MatchId { get; set; }
    public PartyMatch Match { get; set; } = null!;
    public int? CourseId { get; set; }
    [MaxLength(100)] public string Topic { get; set; } = "";
    public int? QuestionId { get; set; }
    /// <summary>The wrong option chosen or the fake answer that fooled someone.</summary>
    [MaxLength(500)] public string Text { get; set; } = "";
    public int UserId { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

/// <summary>Glicko-2 rating of a player, separately for solo and team modes.</summary>
public class PlayerRating
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public User User { get; set; } = null!;
    /// <summary>party | team</summary>
    [MaxLength(10)] public string Mode { get; set; } = "party";
    public double Rating { get; set; } = 1500;
    public double Rd { get; set; } = 350;
    public double Vol { get; set; } = 0.06;
    public int Games { get; set; }
    public int Wins { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}

/// <summary>"Report" in a match (chat message, voice, nickname): goes to the moderation queue.</summary>
public class PlayerReport
{
    public int Id { get; set; }
    public int ReporterId { get; set; }
    public int TargetId { get; set; }
    public User Target { get; set; } = null!;
    /// <summary>chat | voice | name | other</summary>
    [MaxLength(10)] public string Kind { get; set; } = "chat";
    [MaxLength(500)] public string? Text { get; set; }
    [MaxLength(6)] public string? RoomCode { get; set; }
    /// <summary>open | warned | muted | banned | dismissed</summary>
    [MaxLength(12)] public string Status { get; set; } = "open";
    public int? HandledById { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? HandledAt { get; set; }
}

/// <summary>A moderation action that is still in force: chat / voice muted until a date, or a temporary ban from party games.</summary>
public class PlayerSanction
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public User User { get; set; } = null!;
    /// <summary>mute | ban</summary>
    [MaxLength(10)] public string Kind { get; set; } = "mute";
    public DateTime Until { get; set; }
    [MaxLength(300)] public string? Reason { get; set; }
    public int ById { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
