using Game1.Models;
using Microsoft.AspNetCore.DataProtection;

namespace Game1.Services;

/// <summary>
/// Glue for two-factor sign-in: the authenticator secret is stored encrypted (Data Protection), and between the
/// password (or Google / Microsoft) step and the code step the user is remembered only by a short-lived encrypted
/// cookie — nobody is signed in until the code is right.
/// </summary>
public class TwoFactor(IDataProtectionProvider provider)
{
    public const string Cookie = ".edu2fa";
    public static readonly TimeSpan PendingFor = TimeSpan.FromMinutes(5);
    private readonly IDataProtector secrets = provider.CreateProtector("totp-secret");
    private readonly ITimeLimitedDataProtector pending = provider.CreateProtector("totp-pending").ToTimeLimitedDataProtector();

    public record Pending(int UserId, bool Remember, string Method, int SessionVersion);

    public string Protect(string secret) => secrets.Protect(secret);

    public string? SecretOf(User user)
    {
        if (string.IsNullOrEmpty(user.TotpSecret)) return null;
        try { return secrets.Unprotect(user.TotpSecret); }
        catch (System.Security.Cryptography.CryptographicException) { return null; }
    }

    public void Begin(HttpContext http, User user, bool remember, string method) =>
        http.Response.Cookies.Append(Cookie, pending.Protect($"{user.Id}|{(remember ? 1 : 0)}|{method}|{user.SessionVersion}", PendingFor),
            new CookieOptions { HttpOnly = true, Secure = http.Request.IsHttps, SameSite = SameSiteMode.Lax, MaxAge = PendingFor, IsEssential = true });

    public Pending? Read(HttpContext http)
    {
        if (!http.Request.Cookies.TryGetValue(Cookie, out var raw) || string.IsNullOrEmpty(raw)) return null;
        try
        {
            var p = pending.Unprotect(raw).Split('|');
            return new Pending(int.Parse(p[0]), p[1] == "1", p[2], int.Parse(p[3]));
        }
        catch (Exception e) when (e is System.Security.Cryptography.CryptographicException or FormatException or IndexOutOfRangeException) { return null; }
    }

    public static void End(HttpContext http) => http.Response.Cookies.Delete(Cookie);

    /// <summary>Checks an authenticator code or a recovery code and records its use. True when it was right.</summary>
    public bool Check(User user, string? code)
    {
        // recovery codes work even when the secret can't be decrypted (database moved to a machine with other keys)
        if (SecretOf(user) is { } secret && Totp.Verify(secret, code, DateTime.UtcNow, user.TotpLastStep) is long step) { user.TotpLastStep = step; return true; }
        if (Totp.UseRecoveryCode(user.TotpRecovery, code) is { } left) { user.TotpRecovery = left; return true; }
        return false;
    }
}
