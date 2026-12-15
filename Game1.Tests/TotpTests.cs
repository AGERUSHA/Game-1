using Game1.Services;

namespace Game1.Tests;

/// <summary>Two-factor codes: RFC 6238 test vector, drift window, no replay, one-time recovery codes.</summary>
public class TotpTests
{
    // RFC 6238 appendix B, SHA-1 secret "12345678901234567890" in Base32
    private const string RfcSecret = "GEZDGNBVGY3TQOJQGEZDGNBVGY3TQOJQ";

    [Theory]
    [InlineData(59L, "287082")]
    [InlineData(1111111109L, "081804")]
    [InlineData(1234567890L, "005924")]
    [InlineData(2000000000L, "279037")]
    public void Codes_match_the_rfc_test_vectors(long unix, string expected) =>
        Assert.Equal(expected, Totp.Code(RfcSecret, unix / Totp.StepSeconds));

    [Fact]
    public void Verify_accepts_one_step_of_drift_and_refuses_replay()
    {
        var secret = Totp.NewSecret();
        var now = DateTime.UtcNow;
        var step = Totp.StepAt(now);
        Assert.Equal(step - 1, Totp.Verify(secret, Totp.Code(secret, step - 1), now, 0));
        Assert.Equal(step + 1, Totp.Verify(secret, Totp.Code(secret, step + 1), now, 0));
        Assert.Null(Totp.Verify(secret, Totp.Code(secret, step + 2), now, 0));
        Assert.Null(Totp.Verify(secret, Totp.Code(secret, step), now, step));      // already used
        Assert.Equal(step, Totp.Verify(secret, Totp.Code(secret, step)[..3] + " " + Totp.Code(secret, step)[3..], now, 0));   // "123 456" is fine
        Assert.Null(Totp.Verify(secret, "abc", now, 0));
    }

    [Fact]
    public void Recovery_codes_work_once_and_are_stored_hashed()
    {
        var (plain, stored) = Totp.NewRecoveryCodes();
        Assert.Equal(Totp.RecoveryCount, plain.Distinct().Count());
        Assert.DoesNotContain(plain[0], stored);
        var left = Totp.UseRecoveryCode(stored, " " + plain[0].ToUpperInvariant() + " ");
        Assert.NotNull(left);
        Assert.Equal(Totp.RecoveryCount - 1, Totp.RecoveryLeft(left));
        Assert.Null(Totp.UseRecoveryCode(left, plain[0]));
        Assert.Null(Totp.UseRecoveryCode(stored, "wrong-code1"));
    }

    [Fact]
    public void Otpauth_uri_carries_secret_and_issuer()
    {
        var uri = Totp.Uri("ABCDEF", "a.b@uni.kz");
        Assert.StartsWith("otpauth://totp/EDU%20AI:a.b%40uni.kz?secret=ABCDEF&issuer=EDU%20AI", uri);
    }
}
