using System.Security.Cryptography;
using System.Text;

namespace Game1.Services;

/// <summary>
/// Time-based one-time codes (RFC 6238: HMAC-SHA1, 30-second steps, 6 digits) for two-factor sign-in with any
/// authenticator app, plus one-time recovery codes. Codes of the previous and next step are accepted (clock drift);
/// a step that was already used is refused, so a code can't be replayed.
/// </summary>
public static class Totp
{
    public const int StepSeconds = 30, Digits = 6, RecoveryCount = 8;
    private const string Base32 = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";

    public static string NewSecret() => ToBase32(RandomNumberGenerator.GetBytes(20));

    public static long StepAt(DateTime utc) => new DateTimeOffset(utc).ToUnixTimeSeconds() / StepSeconds;

    public static string Code(string secret, long step)
    {
        var counter = BitConverter.GetBytes(step);
        if (BitConverter.IsLittleEndian) Array.Reverse(counter);
        var hash = HMACSHA1.HashData(FromBase32(secret), counter);
        var o = hash[^1] & 0x0F;
        var bin = ((hash[o] & 0x7F) << 24) | (hash[o + 1] << 16) | (hash[o + 2] << 8) | hash[o + 3];
        return (bin % 1_000_000).ToString("D6");
    }

    /// <summary>The step the code belongs to (now ± 1), or null. Steps up to <paramref name="lastUsed"/> are refused.</summary>
    public static long? Verify(string secret, string? code, DateTime utc, long lastUsed)
    {
        code = new string((code ?? "").Where(char.IsDigit).ToArray());
        if (code.Length != Digits) return null;
        var now = StepAt(utc);
        for (var s = now - 1; s <= now + 1; s++)
            if (s > lastUsed && CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(Code(secret, s)), Encoding.ASCII.GetBytes(code)))
                return s;
        return null;
    }

    /// <summary>otpauth:// link that authenticator apps read from the QR code.</summary>
    public static string Uri(string secret, string account, string issuer = "EDU AI") =>
        $"otpauth://totp/{System.Uri.EscapeDataString(issuer)}:{System.Uri.EscapeDataString(account)}?secret={secret}&issuer={System.Uri.EscapeDataString(issuer)}&digits={Digits}&period={StepSeconds}";

    /// <summary>New recovery codes: the plain codes to show once, and their hashes to store (";"-joined).</summary>
    public static (List<string> Plain, string Stored) NewRecoveryCodes()
    {
        var plain = Enumerable.Range(0, RecoveryCount).Select(_ =>
        {
            var s = ToBase32(RandomNumberGenerator.GetBytes(6))[..10].ToLowerInvariant();
            return s[..5] + "-" + s[5..];
        }).ToList();
        return (plain, string.Join(';', plain.Select(Hash)));
    }

    /// <summary>Uses up a recovery code: returns the stored list without it, or null when the code doesn't match.</summary>
    public static string? UseRecoveryCode(string? stored, string? code)
    {
        var hashes = (stored ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries).ToList();
        var h = Hash((code ?? "").Trim().ToLowerInvariant());
        return hashes.Remove(h) ? string.Join(';', hashes) : null;
    }

    public static int RecoveryLeft(string? stored) => (stored ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries).Length;

    // recovery codes carry 50 random bits: a plain SHA-256 is enough to keep them unreadable at rest
    private static string Hash(string code) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(code.Replace(" ", ""))));

    private static string ToBase32(byte[] data)
    {
        var sb = new StringBuilder();
        int buffer = 0, bits = 0;
        foreach (var b in data)
        {
            buffer = (buffer << 8) | b; bits += 8;
            while (bits >= 5) { sb.Append(Base32[(buffer >> (bits - 5)) & 31]); bits -= 5; }
        }
        if (bits > 0) sb.Append(Base32[(buffer << (5 - bits)) & 31]);
        return sb.ToString();
    }

    private static byte[] FromBase32(string s)
    {
        var bytes = new List<byte>();
        int buffer = 0, bits = 0;
        foreach (var c in s.TrimEnd('=').ToUpperInvariant())
        {
            var v = Base32.IndexOf(c);
            if (v < 0) continue;
            buffer = (buffer << 5) | v; bits += 5;
            if (bits >= 8) { bytes.Add((byte)(buffer >> (bits - 8))); bits -= 8; }
        }
        return [.. bytes];
    }
}
