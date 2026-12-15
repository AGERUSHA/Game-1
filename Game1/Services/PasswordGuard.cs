using Game1.Models;

namespace Game1.Services;

/// <summary>
/// Stops password guessing on one account (sign-in form and the password checks in Settings):
/// after N wrong passwords in a row the account is locked for M minutes. N, M and whether the lock is on
/// at all come from Admin → Audit → Security policy (PlatformSettings; defaults 10 attempts / 10 minutes).
/// The counter lives on the user row (Users.FailedLogins / LockoutEnd), so it survives a restart.
/// Callers save the changes.
/// </summary>
public static class PasswordGuard
{
    private static PlatformConfig Policy => PlatformSettings.Current;

    public static bool IsLocked(User user) => user.LockoutEnd > DateTime.UtcNow;

    /// <summary>Whole minutes left until the lock ends (at least 1).</summary>
    public static int MinutesLeft(User user) =>
        Math.Max(1, (int)Math.Ceiling(((user.LockoutEnd ?? DateTime.UtcNow) - DateTime.UtcNow).TotalMinutes));

    /// <summary>Counts a wrong password; true when this one locked the account.</summary>
    public static bool Failed(User user)
    {
        if (!Policy.LockoutEnabled) return false;
        if (++user.FailedLogins < Policy.LockoutAttempts) return false;
        user.LockoutEnd = DateTime.UtcNow.AddMinutes(Policy.LockoutMinutes);
        user.FailedLogins = 0;
        return true;
    }

    /// <summary>Right password, or the address was proven by email — start counting from zero.</summary>
    public static void Reset(User user)
    {
        user.FailedLogins = 0;
        user.LockoutEnd = null;
    }
}
