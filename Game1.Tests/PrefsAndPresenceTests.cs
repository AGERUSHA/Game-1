using Game1.Services;

namespace Game1.Tests;

public class PrefsAndPresenceTests
{
    [Fact]
    public void Prefs_accept_known_theme_and_small_json_objects()
    {
        var json = UserPrefs.Build(1734200000000, "dark", "{\"compact\":true}", "{\"music\":true,\"musicVol\":0.3}");
        Assert.NotNull(json);
        Assert.Contains("\"edu_theme\":\"dark\"", json);
    }

    [Theory]
    [InlineData(0, "dark", null, null)]               // no change time
    [InlineData(1, "neon", null, null)]               // unknown theme
    [InlineData(1, null, "[1,2]", null)]              // not an object
    [InlineData(1, null, null, "{broken")]            // not JSON
    public void Prefs_reject_bad_values(long t, string? theme, string? ui, string? audio) =>
        Assert.Null(UserPrefs.Build(t, theme, ui, audio));

    [Fact]
    public void Prefs_reject_oversized_values() =>
        Assert.Null(UserPrefs.Build(1, null, "{\"x\":\"" + new string('a', 700) + "\"}", null));

    [Fact]
    public void Presence_reports_coming_online_once_and_live_connection_keeps_user_online()
    {
        const int id = 987_654;
        Assert.True(Presence.Connect(id));
        Assert.False(Presence.Touch(id));
        Assert.True(Presence.IsOnline(id));
        Presence.Disconnect(id);
        Assert.True(Presence.IsOnline(id));      // still inside the 3-minute window
        Assert.DoesNotContain(id, Presence.Expire());
    }
}
