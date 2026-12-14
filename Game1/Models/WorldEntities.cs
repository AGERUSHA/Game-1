using System.ComponentModel.DataAnnotations;

namespace Game1.Models;

/// <summary>
/// One line of the Coins journal ("Digital world" economy). The balance is the sum of a user's lines: earning is a
/// positive line, a purchase a negative one, an admin correction either. (UserId, RefKey) is unique, so the same reward
/// (a round, a mission, a cup prize) can never be paid twice, even by two requests at once.
/// </summary>
public class CoinTx
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public User User { get; set; } = null!;
    public int Amount { get; set; }
    /// <summary>game | island | mission | cup | weekly | chest | shop | admin</summary>
    [MaxLength(20)] public string Kind { get; set; } = "";
    [MaxLength(200)] public string Title { get; set; } = "";
    [MaxLength(120)] public string RefKey { get; set; } = "";
    /// <summary>Admin corrections: why, and who made them.</summary>
    [MaxLength(300)] public string? Reason { get; set; }
    public int? ActorId { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

/// <summary>A cosmetic item bought with Coins (pet, avatar frame, island decor). Bought once, worn or not.</summary>
public class InventoryItem
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public User User { get; set; } = null!;
    [MaxLength(40)] public string ItemKey { get; set; } = "";
    public bool Equipped { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
