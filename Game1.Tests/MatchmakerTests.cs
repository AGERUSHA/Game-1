using Game1.Services;

namespace Game1.Tests;

public class MatchmakerTests
{
    private static readonly DateTime T0 = new(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void Close_ratings_pair_at_once_far_ones_after_the_gap_has_grown()
    {
        var mm = new Matchmaker();
        var rooms = 0;
        string Room(Matchmaker.Ticket a, Matchmaker.Ticket b) => "R" + ++rooms;

        Assert.Equal("waiting", mm.Enqueue(new(1, "memory", 5, 1500, T0), Room, T0).State);
        Assert.Equal("waiting", mm.Enqueue(new(2, "memory", 5, 1800, T0), Room, T0).State);   // 300 apart: not yet
        Assert.Equal("waiting", mm.Enqueue(new(3, "run", 5, 1500, T0), Room, T0).State);      // another game
        var close = mm.Enqueue(new(4, "memory", 5, 1550, T0), Room, T0);
        Assert.Equal("matched", close.State);
        Assert.Equal(close.Code, mm.Poll(1, T0).Code);

        // after 20 s of waiting the gap is 300: player 2 now matches a 1500
        var later = T0.AddSeconds(20);
        Assert.Equal("matched", mm.Enqueue(new(5, "memory", 5, 1500, later), Room, later).State);
        Assert.Equal("matched", mm.Poll(2, later).State);
    }

    [Fact]
    public void A_lonely_player_times_out_and_a_blocked_pair_is_never_made()
    {
        var mm = new Matchmaker();
        string Room(Matchmaker.Ticket a, Matchmaker.Ticket b) => "R";
        mm.Enqueue(new(1, "memory", 5, 1500, T0), Room, T0);
        Assert.Equal("waiting", mm.Enqueue(new(2, "memory", 5, 1500, T0), Room, T0, canPair: other => other != 1).State);
        Assert.Equal("waiting", mm.Poll(1, T0.AddSeconds(30)).State);
        Assert.Equal("timeout", mm.Poll(1, T0.AddSeconds(61)).State);
        Assert.Equal("none", mm.Poll(1, T0.AddSeconds(62)).State);
        mm.Cancel(2);
        Assert.Equal("none", mm.Poll(2, T0).State);
    }
}
