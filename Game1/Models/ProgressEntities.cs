using System.ComponentModel.DataAnnotations;

namespace Game1.Models;

// ------------------------------------------------------------------
// Gamification, notifications and study tools (flashcards, focus, shop).
// XP is an append-only log: level, streak, league and charts are computed from it.
// ------------------------------------------------------------------

/// <summary>
/// One XP award. RefKey makes awards idempotent ("lesson:12", "test:5:80", "quest:2026-10-19:test"),
/// so repeating an action never pays twice. Kind: lesson | test | assignment | flashcards | focus | quest | achievement | bonus.
/// Title is the subject (lesson / test name); the "Lesson …" prefix is added in the reader's language.
/// </summary>
public class XpEventEntity
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public User User { get; set; } = null!;
    public int Amount { get; set; }
    [MaxLength(20)] public string Kind { get; set; } = "";
    [MaxLength(200)] public string Title { get; set; } = "";
    [MaxLength(120)] public string RefKey { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

/// <summary>
/// Kind says which template renders it (Services/NotificationTexts.cs) and Args holds its values as JSON —
/// so the text appears in the reader's language, not the language of whoever triggered it.
/// </summary>
public class NotificationEntity
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public User User { get; set; } = null!;
    [MaxLength(30)] public string Kind { get; set; } = "";
    [MaxLength(2000)] public string Args { get; set; } = "{}";
    [MaxLength(300)] public string? Href { get; set; }
    /// <summary>Prevents duplicates of the same event ("due:12", "level:5").</summary>
    [MaxLength(120)] public string? RefKey { get; set; }
    public int Xp { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? ReadAt { get; set; }
}

public class UserAchievement
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public User User { get; set; } = null!;
    [MaxLength(50)] public string Key { get; set; } = "";
    public DateTime UnlockedAt { get; set; } = DateTime.UtcNow;
}

/// <summary>A flashcard deck: of a course (CourseId) or a student's own (OwnerId, e.g. mistakes from tests).</summary>
public class DeckEntity
{
    public int Id { get; set; }
    public int? CourseId { get; set; }
    public CourseEntity? Course { get; set; }
    public int? OwnerId { get; set; }
    [MaxLength(200)] public string Title { get; set; } = "";
    [MaxLength(50)] public string Icon { get; set; } = "layers";
    public List<FlashcardEntity> Cards { get; set; } = [];
}

public class FlashcardEntity
{
    public int Id { get; set; }
    public int DeckId { get; set; }
    public DeckEntity Deck { get; set; } = null!;
    [MaxLength(500)] public string Front { get; set; } = "";
    [MaxLength(2000)] public string Back { get; set; } = "";
    [MaxLength(100)] public string Topic { get; set; } = "";
    [MaxLength(2000)] public string? Code { get; set; }
}

/// <summary>Spaced repetition state of one card for one student (Leitner boxes 0–5).</summary>
public class CardReview
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public User User { get; set; } = null!;
    public int CardId { get; set; }
    public FlashcardEntity Card { get; set; } = null!;
    public int Box { get; set; }
    public DateTime DueAt { get; set; } = DateTime.UtcNow;
    public DateTime ReviewedAt { get; set; } = DateTime.UtcNow;
    public int Reviews { get; set; }
}

public class FocusSession
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public User User { get; set; } = null!;
    public int Minutes { get; set; }
    [MaxLength(80)] public string Task { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

/// <summary>Something bought in the XP shop. Boosts are consumables; owl items and themes can be equipped.</summary>
public class Purchase
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public User User { get; set; } = null!;
    [MaxLength(50)] public string ItemKey { get; set; } = "";
    public int Price { get; set; }
    public bool Equipped { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

/// <summary>AI assistant chat history. Role: user | ai.</summary>
public class AiMessage
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public User User { get; set; } = null!;
    [MaxLength(10)] public string Role { get; set; } = "user";
    public string Text { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

/// <summary>
/// A closed league week for one student: place within their tier and the tier they go to next.
/// The student's current tier is TierAfter of their latest row (none yet → 0, Bronze).
/// </summary>
public class LeagueResult
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public User User { get; set; } = null!;
    /// <summary>Monday of the closed week.</summary>
    public DateOnly WeekStart { get; set; }
    public int Tier { get; set; }
    public int Rank { get; set; }
    public int WeekXp { get; set; }
    public int TierAfter { get; set; }
}
