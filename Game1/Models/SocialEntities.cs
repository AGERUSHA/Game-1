using System.ComponentModel.DataAnnotations;

namespace Game1.Models;

/// <summary>
/// A friendship between two students. One row per pair: UserId sent the request to FriendId.
/// Status: pending (waiting for FriendId), accepted, blocked (UserId blocked FriendId: no requests, no shared rooms).
/// </summary>
public class Friendship
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public User User { get; set; } = null!;
    public int FriendId { get; set; }
    public User Friend { get; set; } = null!;
    [MaxLength(10)] public string Status { get; set; } = "pending";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? AcceptedAt { get; set; }
}

/// <summary>A friend's like on someone's island (one per visitor and island).</summary>
public class IslandLike
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public User User { get; set; } = null!;
    public int OwnerId { get; set; }
    public User Owner { get; set; } = null!;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
