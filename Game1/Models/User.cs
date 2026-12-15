using System.ComponentModel.DataAnnotations;

namespace Game1.Models;

/// <summary>
/// Account stored in SQL Server (table dbo.Users).
/// The plain password is never stored — only its salted PBKDF2 hash.
/// </summary>
public class User
{
    public int Id { get; set; }

    [MaxLength(100)] public string FirstName { get; set; } = "";
    [MaxLength(100)] public string LastName { get; set; } = "";

    [MaxLength(256)] public string Email { get; set; } = "";

    /// <summary>PBKDF2 (HMAC-SHA512, 100k iterations, random salt) — see PasswordHasher&lt;T&gt;.</summary>
    [MaxLength(512)] public string PasswordHash { get; set; } = "";

    /// <summary>student | teacher | dean | admin (curator and class leader come from StudyGroup, see AccessService).</summary>
    [MaxLength(20)] public string Role { get; set; } = "student";

    /// <summary>active | blocked — blocked users cannot sign in.</summary>
    [MaxLength(20)] public string Status { get; set; } = "active";

    /// <summary>The owner proved the address (6-digit code, reset link, or Google / Microsoft). Unconfirmed accounts cannot sign in.</summary>
    public bool EmailConfirmed { get; set; }

    /// <summary>Wrong passwords in a row; at 10 the account is locked until <see cref="LockoutEnd"/>.</summary>
    public int FailedLogins { get; set; }
    public DateTime? LockoutEnd { get; set; }

    /// <summary>Copied into the auth cookie; an admin raising it ("End sessions") signs the user out on every device.</summary>
    public int SessionVersion { get; set; }

    /// <summary>Study group, e.g. IT-2101 (league, teacher's student list).</summary>
    [MaxLength(30)] public string? Group { get; set; }

    /// <summary>Group in the university structure; <see cref="Group"/> keeps its name for lists and reports.</summary>
    public int? GroupId { get; set; }
    public StudyGroup? StudyGroup { get; set; }

    /// <summary>Settings → "Less animation": celebrations and motion are cut to a minimum on every device.</summary>
    public bool ReduceMotion { get; set; }

    /// <summary>Notification categories the user turned off, comma-separated (see Notifier.Category).</summary>
    [MaxLength(100)] public string? NotifyOff { get; set; }

    /// <summary>Two-factor sign-in: authenticator secret (encrypted with Data Protection), whether it is on,
    /// the last used 30-second step (no replay) and hashed one-time recovery codes.</summary>
    [MaxLength(300)] public string? TotpSecret { get; set; }
    public bool TotpEnabled { get; set; }
    public long TotpLastStep { get; set; }
    [MaxLength(600)] public string? TotpRecovery { get; set; }

    /// <summary>Browser preferences synced between devices: JSON with theme, interface and sound settings
    /// (localStorage keys edu_theme / edu_ui / edu_audio) plus the time of the last change.</summary>
    [MaxLength(2000)] public string? Prefs { get; set; }

    /// <summary>House for the semester score: burkit | barys | tulpar | uki (null = not chosen yet).</summary>
    [MaxLength(20)] public string? House { get; set; }

    /// <summary>Uploaded photo, e.g. /uploads/avatars/12-ab34cd.webp (null → initials).</summary>
    [MaxLength(300)] public string? AvatarUrl { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? LastLoginAt { get; set; }
}

public class LoginViewModel
{
    [Required, EmailAddress] public string Email { get; set; } = "";
    [Required] public string Password { get; set; } = "";
    public bool RememberMe { get; set; } = true;
    public string? ReturnUrl { get; set; }
}

/// <summary>Admin → "Add user" form.</summary>
public class CreateUserViewModel
{
    public string Role { get; set; } = "student";
    [Required, MaxLength(100)] public string FirstName { get; set; } = "";
    [Required, MaxLength(100)] public string LastName { get; set; } = "";
    [Required, EmailAddress, MaxLength(256)] public string Email { get; set; } = "";
    [Required, MinLength(8)] public string Password { get; set; } = "";
}

public class RegisterViewModel
{
    public string Role { get; set; } = "student";
    [Required, MaxLength(100)] public string FirstName { get; set; } = "";
    [Required, MaxLength(100)] public string LastName { get; set; } = "";
    [Required, EmailAddress, MaxLength(256)] public string Email { get; set; } = "";
    [Required, MinLength(8)] public string Password { get; set; } = "";
    [Required, Compare(nameof(Password))] public string ConfirmPassword { get; set; } = "";
    /// <summary>Where to go after the email is confirmed — e.g. /join/i/{token} from an invitation letter.</summary>
    public string? ReturnUrl { get; set; }
}

/// <summary>
/// Link between an account and an external provider (Google / Microsoft).
/// ProviderKey is the provider's stable user id ("sub"), not the email.
/// </summary>
public class ExternalLogin
{
    public int Id { get; set; }
    [MaxLength(50)] public string Provider { get; set; } = "";
    [MaxLength(200)] public string ProviderKey { get; set; } = "";
    public int UserId { get; set; }
    public User User { get; set; } = null!;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

/// <summary>Confirm the local password to attach Google / Microsoft to an existing account.</summary>
public class LinkAccountViewModel
{
    public string Provider { get; set; } = "";
    public string Email { get; set; } = "";
    public string? Password { get; set; }
    public string? ReturnUrl { get; set; }
}

/// <summary>
/// One-time 6-digit code sent by email (confirm address / reset password).
/// Only the SHA-256 hash is stored; one active code per user and purpose.
/// </summary>
public class EmailCode
{
    public const string Confirm = "confirm";
    public const string Reset = "reset";

    public int Id { get; set; }
    public int UserId { get; set; }
    public User User { get; set; } = null!;
    [MaxLength(20)] public string Purpose { get; set; } = "";
    [MaxLength(64)] public string CodeHash { get; set; } = "";
    public int Attempts { get; set; }
    public DateTime ExpiresAt { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
