using Game1.Data;
using Game1.Models;
using Microsoft.EntityFrameworkCore;

namespace Game1.Services;

/// <summary>Flashcard reviews (Leitner boxes) and focus sessions.</summary>
public class StudyStore(AppDbContext db, Progression progression)
{
    /// <summary>Days until the next review per box after a "good" answer.</summary>
    private static readonly int[] Interval = [0, 1, 2, 4, 8, 16];

    /// <summary>XP per rating; paid once per card per day.</summary>
    public static int CardXp(string grade) => grade switch { "again" => 1, "hard" => 2, "good" => 4, "easy" => 5, _ => 0 };

    /// <summary>
    /// again → box 0 (back in 10 min), hard → same box tomorrow, good → next box, easy → two boxes up.
    /// Returns the XP actually paid (0 if this card already paid today), or null if the card can't be reviewed.
    /// </summary>
    public async Task<int?> ReviewAsync(int userId, int cardId, string grade)
    {
        if (CardXp(grade) == 0) return null;
        var card = await db.Flashcards.Include(c => c.Deck).FirstOrDefaultAsync(c => c.Id == cardId);
        if (card == null || !await CanSeeDeckAsync(userId, card.Deck)) return null;

        var r = await db.CardReviews.FirstOrDefaultAsync(x => x.UserId == userId && x.CardId == cardId);
        if (r == null) db.CardReviews.Add(r = new CardReview { UserId = userId, CardId = cardId });
        r.Box = grade switch { "again" => 0, "hard" => Math.Max(1, r.Box), "good" => Math.Min(5, r.Box + 1), _ => Math.Min(5, r.Box + 2) };
        r.DueAt = grade == "again" ? DateTime.UtcNow.AddMinutes(10) : DateTime.UtcNow.Date.AddDays(grade == "hard" ? 1 : Interval[r.Box]);
        r.ReviewedAt = DateTime.UtcNow;
        r.Reviews++;
        await db.SaveChangesAsync();

        return await progression.AwardAsync(userId, CardXp(grade), "flashcards", card.Front, $"fc:{cardId}:{Progression.Today:yyyy-MM-dd}");
    }

    /// <summary>Course decks are open to enrolled students; personal decks only to their owner.</summary>
    public async Task<bool> CanSeeDeckAsync(int userId, DeckEntity d) =>
        d.OwnerId == userId || (d.CourseId is int c && await db.Enrollments.AnyAsync(e => e.UserId == userId && e.CourseId == c));

    /// <summary>The student's own deck ("My cards"), created on first use.</summary>
    public async Task<DeckEntity> PersonalDeckAsync(int userId, string title)
    {
        var d = await db.Decks.FirstOrDefaultAsync(x => x.OwnerId == userId);
        if (d != null) return d;
        db.Decks.Add(d = new DeckEntity { OwnerId = userId, Title = title, Icon = "bookmark" });
        await db.SaveChangesAsync();
        return d;
    }

    public async Task AddCardAsync(int userId, string deckTitle, string front, string back, string topic, string? code = null)
    {
        var deck = await PersonalDeckAsync(userId, deckTitle);
        static string Cut(string s, int n) => s.Length > n ? s[..n] : s;
        if (await db.Flashcards.AnyAsync(c => c.DeckId == deck.Id && c.Front == front)) return;
        db.Flashcards.Add(new FlashcardEntity { DeckId = deck.Id, Front = Cut(front.Trim(), 500), Back = Cut(back.Trim(), 2000), Topic = Cut(topic.Trim(), 100), Code = code });
        await db.SaveChangesAsync();
    }

    public async Task<bool> DeleteCardAsync(int userId, int cardId)
    {
        var card = await db.Flashcards.Include(c => c.Deck).FirstOrDefaultAsync(c => c.Id == cardId && c.Deck.OwnerId == userId);
        if (card == null) return false;
        await db.CardReviews.Where(r => r.CardId == cardId).ExecuteDeleteAsync();
        db.Flashcards.Remove(card);
        await db.SaveChangesAsync();
        return true;
    }

    // ------------------------------------------------------------------ focus

    /// <summary>
    /// Logs a finished focus block (5–90 min). A block can't end sooner than its length after the previous
    /// one, so the timer can't be "fast-forwarded". 1 XP per minute, at most 200 focus XP a day.
    /// </summary>
    public async Task<int?> LogFocusAsync(int userId, int minutes, string? task)
    {
        if (minutes is < 5 or > 90) return null;
        var last = await db.FocusSessions.Where(f => f.UserId == userId).OrderByDescending(f => f.CreatedAt).Select(f => (DateTime?)f.CreatedAt).FirstOrDefaultAsync();
        if (last > DateTime.UtcNow.AddMinutes(-minutes + 1)) return null;

        var s = new FocusSession { UserId = userId, Minutes = minutes, Task = (task ?? "").Trim() is { Length: > 80 } t ? t[..80] : (task ?? "").Trim() };
        db.FocusSessions.Add(s);
        await db.SaveChangesAsync();

        var from = Progression.DayStartUtc(Progression.Today);
        var today = await db.XpEvents.Where(x => x.UserId == userId && x.Kind == "focus" && x.CreatedAt >= from).SumAsync(x => (int?)x.Amount) ?? 0;
        var xp = Math.Min(minutes, Math.Max(0, 200 - today));
        return await progression.AwardAsync(userId, xp, "focus", s.Task, $"focus:{s.Id}");
    }
}
