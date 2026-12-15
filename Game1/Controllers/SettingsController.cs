using System.Security.Claims;
using Game1.Data;
using Game1.Models;
using Game1.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

namespace Game1.Controllers;

/// <summary>Account settings: profile, photo, password, delete account — saved to SQL Server.</summary>
[Authorize]
public class SettingsController(IEduDataService data, AppDbContext db, IPasswordHasher<User> hasher,
    LangService L, IWebHostEnvironment env, AssignmentStore assignments, TwoFactor twoFactor, AuditLog audit, EmailSender email) : Controller
{
    private const long MaxAvatarBytes = 2 * 1024 * 1024;

    public async Task<IActionResult> Index()
    {
        var user = await CurrentUserAsync();
        ViewData["HasPassword"] = !string.IsNullOrEmpty(user?.PasswordHash);
        ViewData["NotifyOff"] = user?.NotifyOff ?? "";
        if (user != null)
        {
            ViewData["TotpOn"] = user.TotpEnabled;
            ViewData["TotpLeft"] = Totp.RecoveryLeft(user.TotpRecovery);
            // setup started but not confirmed yet: show the QR code and the key
            if (!user.TotpEnabled && twoFactor.SecretOf(user) is { } secret)
            {
                ViewData["TotpKey"] = secret;
                ViewData["TotpUri"] = Totp.Uri(secret, user.Email);
            }
        }
        ViewData["Providers"] = user == null ? new List<string>()
            : await db.ExternalLogins.Where(l => l.UserId == user.Id).Select(l => l.Provider).ToListAsync();
        return View(data.GetStudent());
    }

    /// <summary>Which notification categories arrive (unchecked = off).</summary>
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveNotifications(string[]? on)
    {
        var user = await CurrentUserAsync();
        if (user == null) return NotFound();
        var keep = (on ?? []).ToHashSet();
        var off = Notifier.Categories.Where(c => !keep.Contains(c)).ToArray();
        user.NotifyOff = off.Length == 0 ? null : string.Join(',', off);
        await db.SaveChangesAsync();
        if (Request.Headers.Accept.ToString().Contains("application/json")) return Json(new { ok = true });
        return Redirect("/Settings?tab=notifications");
    }

    /// <summary>Theme, interface and sound settings from the browser, so they follow the user to other devices.</summary>
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SavePrefs(long t, string? theme, string? ui, string? audio)
    {
        var user = await CurrentUserAsync();
        if (user == null) return NotFound();
        var json = UserPrefs.Build(t, theme, ui, audio);
        if (json == null) return BadRequest();
        user.Prefs = json;
        await db.SaveChangesAsync();
        return Json(new { ok = true });
    }

    // ------------------------------------------------------------------ two-factor sign-in

    /// <summary>Step 1: a new secret for the authenticator app (two-factor stays off until a code proves it works).</summary>
    /// Needs the current password, so a session left open on someone else's computer can't bind a stranger's phone.
    [HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("auth")]
    public async Task<IActionResult> TwoFactorSetup(string? password)
    {
        var user = await CurrentUserAsync();
        if (user == null) return NotFound();
        if (user.TotpEnabled) return Done("security", L.T("Двухфакторный вход уже включён.", "Екі факторлы кіру қосулы.", "Two-factor sign-in is already on."));
        if (TooManyAttempts(user) is { } locked) return locked;
        // accounts with only Google / Microsoft sign-in have no password to ask: that provider already checked them
        if (!string.IsNullOrEmpty(user.PasswordHash) && hasher.VerifyHashedPassword(user, user.PasswordHash, password ?? "") == PasswordVerificationResult.Failed)
            return await WrongAsync(user, "2fa-setup", L.T("Неверный пароль.", "Құпиясөз қате.", "Wrong password."));
        user.TotpSecret = twoFactor.Protect(Totp.NewSecret());
        user.TotpLastStep = 0;
        await db.SaveChangesAsync();
        TempData["Tab"] = "security";
        return RedirectToAction(nameof(Index));
    }

    /// <summary>Step 2: the first code from the app turns two-factor on and shows the recovery codes once.</summary>
    [HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("auth")]
    public async Task<IActionResult> TwoFactorEnable(string? code)
    {
        var user = await CurrentUserAsync();
        if (user == null) return NotFound();
        var secret = twoFactor.SecretOf(user);
        if (user.TotpEnabled || secret == null) return Done("security", L.T("Начните настройку заново.", "Баптауды қайта бастаңыз.", "Please start the setup again."), error: true);
        if (Totp.Verify(secret, code, DateTime.UtcNow, user.TotpLastStep) is not long step)
            return Done("security", L.T("Код не подошёл. Проверьте, что время на телефоне точное.", "Код сәйкес келмеді. Телефондағы уақыттың дәлдігін тексеріңіз.", "That code didn't match. Make sure the phone's clock is right."), error: true);
        var (plain, stored) = Totp.NewRecoveryCodes();
        user.TotpEnabled = true; user.TotpLastStep = step; user.TotpRecovery = stored;
        await db.SaveChangesAsync();
        await audit.LogAsync("security", "2fa-on", null, user.Email, user.Id);
        await NotifyAsync(user, true);
        TempData["RecoveryCodes"] = string.Join(' ', plain);
        return Done("security", L.T("Двухфакторный вход включён. Сохраните резервные коды.", "Екі факторлы кіру қосылды. Резервтік кодтарды сақтаңыз.", "Two-factor sign-in is on. Save your recovery codes."));
    }

    /// <summary>New recovery codes (the old ones stop working); needs a current code.</summary>
    [HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("auth")]
    public async Task<IActionResult> TwoFactorRecovery(string? code)
    {
        var user = await CurrentUserAsync();
        if (user == null) return NotFound();
        if (!user.TotpEnabled) return Done("security", L.T("Двухфакторный вход выключен.", "Екі факторлы кіру өшірулі.", "Two-factor sign-in is off."), error: true);
        if (TooManyAttempts(user) is { } locked) return locked;
        if (!await twoFactor.ConsumeAsync(db, user, code)) return await WrongAsync(user, "2fa-recovery-failed", L.T("Неверный код.", "Код қате.", "Wrong code."));
        PasswordGuard.Reset(user);
        var (plain, stored) = Totp.NewRecoveryCodes();
        user.TotpRecovery = stored;
        await db.SaveChangesAsync();
        await audit.LogAsync("security", "2fa-recovery-codes", null, user.Email, user.Id);
        TempData["RecoveryCodes"] = string.Join(' ', plain);
        return Done("security", L.T("Новые резервные коды готовы, старые больше не работают.", "Жаңа резервтік кодтар дайын, ескілері енді жұмыс істемейді.", "New recovery codes are ready; the old ones no longer work."));
    }

    /// <summary>Turns two-factor off; needs a current code (or a recovery code) so a borrowed session can't do it.</summary>
    [HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("auth")]
    public async Task<IActionResult> TwoFactorDisable(string? code)
    {
        var user = await CurrentUserAsync();
        if (user == null) return NotFound();
        if (!user.TotpEnabled)
        {
            user.TotpSecret = null;   // an unfinished setup is simply cancelled
            await db.SaveChangesAsync();
            return Done("security", L.T("Настройка отменена.", "Баптау тоқтатылды.", "Setup cancelled."));
        }
        if (TooManyAttempts(user) is { } locked) return locked;
        if (!await twoFactor.ConsumeAsync(db, user, code)) return await WrongAsync(user, "2fa-off-failed", L.T("Неверный код.", "Код қате.", "Wrong code."));
        PasswordGuard.Reset(user);
        user.TotpEnabled = false; user.TotpSecret = null; user.TotpRecovery = null; user.TotpLastStep = 0;
        await db.SaveChangesAsync();
        await audit.LogAsync("security", "2fa-off", null, user.Email, user.Id, alert: true);
        await NotifyAsync(user, false);
        return Done("security", L.T("Двухфакторный вход выключен.", "Екі факторлы кіру өшірілді.", "Two-factor sign-in is off."));
    }

    /// <summary>Same lockout as sign-in: after several wrong codes / passwords the account waits.</summary>
    private IActionResult? TooManyAttempts(User user) => PasswordGuard.IsLocked(user)
        ? Done("security", L.T($"Слишком много неверных попыток. Подождите {PasswordGuard.MinutesLeft(user)} мин.", $"Қате әрекеттер тым көп. {PasswordGuard.MinutesLeft(user)} мин. күтіңіз.", $"Too many wrong attempts. Wait {PasswordGuard.MinutesLeft(user)} min."), error: true)
        : null;

    private async Task<IActionResult> WrongAsync(User user, string action, string message)
    {
        var locked = PasswordGuard.Failed(user);
        await db.SaveChangesAsync();
        await audit.LogAsync("security", action, null, user.Email, user.Id, alert: locked);
        return Done("security", message, error: true);
    }

    /// <summary>An email about the change, so the owner learns of it even if someone else made it (best effort).</summary>
    private async Task NotifyAsync(User user, bool on)
    {
        if (!email.IsConfigured) return;
        var subject = on ? L.T("Включён двухфакторный вход", "Екі факторлы кіру қосылды", "Two-factor sign-in turned on")
                         : L.T("Выключен двухфакторный вход", "Екі факторлы кіру өшірілді", "Two-factor sign-in turned off");
        var body = L.T("Если это были не вы, смените пароль и напишите администратору.", "Егер бұл сіз болмасаңыз, құпиясөзді ауыстырып, әкімшіге жазыңыз.", "If this wasn't you, change your password and contact an administrator.");
        try { await email.SendAsync(user.Email, subject + " · EDU AI", $"<p>{System.Net.WebUtility.HtmlEncode(subject)} ({DateTime.UtcNow:yyyy-MM-dd HH:mm} UTC).</p><p>{System.Net.WebUtility.HtmlEncode(body)}</p>"); }
        catch (Exception) { /* mail is a courtesy here; the change itself is already saved and audited */ }
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveProfile(string? firstName, string? lastName)
    {
        var user = await CurrentUserAsync();
        if (user == null) return Challenge();

        firstName = firstName?.Trim() ?? "";
        lastName = lastName?.Trim() ?? "";
        if (firstName.Length is 0 or > 100 || lastName.Length > 100)
            return Done("profile", L.T("Укажите имя (до 100 символов).", "Атыңызды көрсетіңіз (100 таңбаға дейін).", "Enter your first name (up to 100 characters)."), error: true);

        user.FirstName = firstName;
        user.LastName = lastName;
        await db.SaveChangesAsync();
        await UserSession.RefreshAsync(HttpContext, user);   // new name in the top bar right away
        return Done("profile", L.T("Профиль сохранён.", "Профиль сақталды.", "Profile saved."));
    }

    [HttpPost, ValidateAntiForgeryToken, RequestSizeLimit(MaxAvatarBytes + 64 * 1024)]
    public async Task<IActionResult> UploadAvatar(IFormFile? photo)
    {
        var user = await CurrentUserAsync();
        if (user == null) return Challenge();

        var badFile = L.T("Загрузите изображение JPG, PNG или WebP до 2 МБ.", "2 МБ-қа дейінгі JPG, PNG немесе WebP суретін жүктеңіз.", "Upload a JPG, PNG or WebP image up to 2 MB.");
        if (photo == null || photo.Length == 0 || photo.Length > MaxAvatarBytes) return Done("profile", badFile, error: true);

        // Trust the file's actual bytes, not its name or the browser's content type.
        await using var ms = new MemoryStream();
        await photo.CopyToAsync(ms);
        var bytes = ms.ToArray();
        var ext = DetectImage(bytes);
        if (ext == null) return Done("profile", badFile, error: true);

        var dir = Path.Combine(env.WebRootPath, "uploads", "avatars");
        Directory.CreateDirectory(dir);
        var fileName = $"{user.Id}-{Guid.NewGuid():N}{ext}";
        await System.IO.File.WriteAllBytesAsync(Path.Combine(dir, fileName), bytes);

        DeleteAvatarFile(user.AvatarUrl);
        user.AvatarUrl = $"/uploads/avatars/{fileName}";
        await db.SaveChangesAsync();
        await UserSession.RefreshAsync(HttpContext, user);
        return Done("profile", L.T("Фото обновлено.", "Фото жаңартылды.", "Photo updated."));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> RemoveAvatar()
    {
        var user = await CurrentUserAsync();
        if (user == null) return Challenge();
        DeleteAvatarFile(user.AvatarUrl);
        user.AvatarUrl = null;
        await db.SaveChangesAsync();
        await UserSession.RefreshAsync(HttpContext, user);
        return Done("profile", L.T("Фото удалено.", "Фото жойылды.", "Photo removed."));
    }

    [HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("auth")]
    public async Task<IActionResult> ChangePassword(string? currentPassword, string? newPassword, string? confirmPassword)
    {
        var user = await CurrentUserAsync();
        if (user == null) return Challenge();

        // Accounts created via Google / Microsoft have no password yet — they may set one without the current.
        if (!string.IsNullOrEmpty(user.PasswordHash))
        {
            if (PasswordGuard.IsLocked(user)) return Locked(user);
            if (!await CheckPasswordAsync(user, currentPassword))
                return Done("security", L.T("Текущий пароль неверный.", "Ағымдағы құпиясөз қате.", "Current password is incorrect."), error: true);
        }
        if ((newPassword?.Length ?? 0) < 8)
            return Done("security", L.T("Новый пароль — минимум 8 символов.", "Жаңа құпиясөз — кемінде 8 таңба.", "New password must be at least 8 characters."), error: true);
        if (newPassword != confirmPassword)
            return Done("security", L.T("Пароли не совпадают.", "Құпиясөздер сәйкес емес.", "Passwords do not match."), error: true);

        user.PasswordHash = hasher.HashPassword(user, newPassword!);
        await db.SaveChangesAsync();
        return Done("security", L.T("Пароль обновлён.", "Құпиясөз жаңартылды.", "Password updated."));
    }

    [HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("auth")]
    public async Task<IActionResult> DeleteAccount(string? password)
    {
        var user = await CurrentUserAsync();
        if (user == null) return Challenge();

        if (!string.IsNullOrEmpty(user.PasswordHash))
        {
            if (PasswordGuard.IsLocked(user)) return Locked(user);
            if (!await CheckPasswordAsync(user, password))
                return Done("security", L.T("Неверный пароль — аккаунт не удалён.", "Құпиясөз қате — аккаунт жойылмады.", "Wrong password — account not deleted."), error: true);
        }
        if (user.Role == "admin" && await db.Users.CountAsync(u => u.Role == "admin" && u.Status == "active") <= 1)
            return Done("security", L.T("Нельзя удалить последнего администратора.", "Соңғы әкімшіні жоюға болмайды.", "The last administrator cannot be deleted."), error: true);

        DeleteAvatarFile(user.AvatarUrl);
        await assignments.DeleteUserFilesAsync(user.Id);
        await AccessService.ReleaseUserAsync(db, user.Id);
        db.Users.Remove(user);   // external logins, progress, attempts, submissions are removed by cascade
        await db.SaveChangesAsync();
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return Redirect("/");
    }

    /// <summary>Checks the password; wrong ones count towards the same lockout as the sign-in form.</summary>
    private async Task<bool> CheckPasswordAsync(User user, string? password)
    {
        var ok = hasher.VerifyHashedPassword(user, user.PasswordHash, password ?? "") != PasswordVerificationResult.Failed;
        if (ok) PasswordGuard.Reset(user); else PasswordGuard.Failed(user);
        await db.SaveChangesAsync();
        return ok;
    }

    private IActionResult Locked(User user)
    {
        var minutes = PasswordGuard.MinutesLeft(user);
        return Done("security", L.T($"Слишком много неверных попыток. Подождите {minutes} мин.", $"Қате әрекеттер тым көп. {minutes} мин. күтіңіз.", $"Too many wrong attempts. Wait {minutes} min."), error: true);
    }

    private async Task<User?> CurrentUserAsync() =>
        int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? await db.Users.FindAsync(id) : null;

    private IActionResult Done(string tab, string message, bool error = false)
    {
        TempData[error ? "Error" : "Success"] = message;
        TempData["Tab"] = tab;
        var back = Request.HasFormContentType ? Request.Form["returnUrl"].ToString() : "";
        return Url.IsLocalUrl(back) ? LocalRedirect(back) : RedirectToAction(nameof(Index));
    }

    /// <summary>Returns the file extension for JPEG / PNG / WebP by magic bytes, otherwise null.</summary>
    private static string? DetectImage(byte[] b)
    {
        if (b.Length > 3 && b[0] == 0xFF && b[1] == 0xD8 && b[2] == 0xFF) return ".jpg";
        if (b.Length > 8 && b.AsSpan(0, 8).SequenceEqual(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A })) return ".png";
        if (b.Length > 12 && b.AsSpan(0, 4).SequenceEqual("RIFF"u8) && b.AsSpan(8, 4).SequenceEqual("WEBP"u8)) return ".webp";
        return null;
    }

    private void DeleteAvatarFile(string? url)
    {
        if (string.IsNullOrEmpty(url) || !url.StartsWith("/uploads/avatars/")) return;
        var path = Path.Combine(env.WebRootPath, "uploads", "avatars", Path.GetFileName(url));
        if (System.IO.File.Exists(path)) System.IO.File.Delete(path);
    }
}
