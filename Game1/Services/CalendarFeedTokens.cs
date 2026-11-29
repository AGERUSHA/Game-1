using Game1.Models;
using Microsoft.AspNetCore.DataProtection;

namespace Game1.Services;

/// <summary>
/// Secret token in a student's calendar subscription link (Google / Outlook / Apple fetch it without signing in).
/// The token carries the user id and session version, so "End sessions" in Admin → Audit also revokes old links.
/// </summary>
public class CalendarFeedTokens(IDataProtectionProvider provider)
{
    private readonly IDataProtector protector = provider.CreateProtector("Game1.CalendarFeed.v1");

    public string Create(User user) => protector.Protect($"{user.Id}|{user.SessionVersion}");

    public (int UserId, int Version)? Read(string? token)
    {
        if (string.IsNullOrEmpty(token)) return null;
        try
        {
            var p = protector.Unprotect(token).Split('|');
            return p.Length == 2 && int.TryParse(p[0], out var id) && int.TryParse(p[1], out var v) ? (id, v) : null;
        }
        catch (System.Security.Cryptography.CryptographicException) { return null; }
    }
}
