using System.Security.Cryptography;
using Game1.Data;
using Game1.Models;
using Microsoft.EntityFrameworkCore;

namespace Game1.Services;

/// <summary>
/// Course invitations: reusable links / 6-character codes (with expiry, seat limit, approval, revoke),
/// personal invitations by email or by whole groups / cohorts / faculties, and the status funnel the teacher sees
/// (sent → opened → registered → accepted / declined / expired). Letters go through <see cref="InviteMailer"/> in the background,
/// so there is no 50-address limit any more.
/// </summary>
public class InviteService(AppDbContext db, Notifier notifier)
{
    /// <summary>No 0/O, 1/I/L — the code is read off a projector and typed on a phone.</summary>
    private const string Alphabet = "ABCDEFGHJKMNPQRSTUVWXYZ23456789";

    public static string RandomCode(int length = 6) =>
        string.Create(length, 0, (span, _) => { for (var i = 0; i < span.Length; i++) span[i] = Alphabet[RandomNumberGenerator.GetInt32(Alphabet.Length)]; });

    public static string RandomToken() => Convert.ToHexString(RandomNumberGenerator.GetBytes(16)).ToLowerInvariant();

    public static string NormalizeCode(string? code) => new((code ?? "").ToUpperInvariant().Where(char.IsLetterOrDigit).Take(6).ToArray());

    // ------------------------------------------------------------------ links and codes

    public async Task<CourseInviteLink> CreateLinkAsync(int courseId, int? sectionId, int days, int maxUses, bool approval, int by)
    {
        string code;
        do code = RandomCode(); while (await db.CourseInviteLinks.AnyAsync(l => l.Code == code));
        var link = new CourseInviteLink
        {
            CourseId = courseId, SectionId = sectionId, Code = code, CreatedById = by,
            ExpiresAt = days > 0 ? DateTime.UtcNow.AddDays(Math.Min(days, 365)) : null,
            MaxUses = Math.Clamp(maxUses, 0, 100000), NeedsApproval = approval,
        };
        db.CourseInviteLinks.Add(link);
        await db.SaveChangesAsync();
        return link;
    }

    /// <summary>Why a link can't be used now, or null when it can.</summary>
    public static string? LinkProblem(CourseInviteLink l) =>
        l.Revoked ? "revoked" : l.ExpiresAt is { } e && e < DateTime.UtcNow ? "expired" : l.MaxUses > 0 && l.Uses >= l.MaxUses ? "full" : null;

    public Task<CourseInviteLink?> FindLinkAsync(string? code)
    {
        var c = NormalizeCode(code);
        return c.Length != 6 ? Task.FromResult<CourseInviteLink?>(null)
            : db.CourseInviteLinks.Include(l => l.Course).Include(l => l.Section).FirstOrDefaultAsync(l => l.Code == c);
    }

    public record JoinResult(bool Ok, string Outcome, int CourseId);   // Outcome: joined | already | pending | revoked | expired | full | closed | role

    /// <summary>A signed-in user follows a link / types a code.</summary>
    public async Task<JoinResult> JoinByLinkAsync(User user, CourseInviteLink link)
    {
        if (user.Role != "student") return new(false, "role", link.CourseId);
        if (await db.Enrollments.AnyAsync(e => e.UserId == user.Id && e.CourseId == link.CourseId)) return new(true, "already", link.CourseId);
        if (LinkProblem(link) is { } p) return new(false, p, link.CourseId);
        if (link.Course.Status != "published") return new(false, "closed", link.CourseId);
        if (link.SectionId is int sid && await SectionFullAsync(sid)) return new(false, "full", link.CourseId);

        if (link.NeedsApproval)
        {
            var existing = await db.CourseInvites.FirstOrDefaultAsync(i => i.CourseId == link.CourseId && i.UserId == user.Id && i.Status == CourseInvite.Pending);
            if (existing == null)
            {
                db.CourseInvites.Add(new CourseInvite
                {
                    CourseId = link.CourseId, SectionId = link.SectionId, Email = user.Email, UserId = user.Id, Token = RandomToken(),
                    Status = CourseInvite.Pending, LinkId = link.Id, InvitedById = link.CreatedById, OpenedAt = DateTime.UtcNow,
                });
                await db.SaveChangesAsync();
                if (link.Course.TeacherId is int teacher)
                    await notifier.NotifyAsync(teacher, "join_request", new { student = $"{user.FirstName} {user.LastName}".Trim(), course = link.Course.Title }, $"/Teacher/Invites/{link.CourseId}");
            }
            return new(true, "pending", link.CourseId);
        }

        await EnrollAsync(user.Id, link.CourseId, link.SectionId);
        link.Uses++;
        await db.SaveChangesAsync();
        await MarkAcceptedByEmailAsync(user, link.CourseId);
        return new(true, "joined", link.CourseId);
    }

    private async Task<bool> SectionFullAsync(int sectionId)
    {
        var cap = await db.CourseSections.Where(s => s.Id == sectionId).Select(s => s.Capacity).FirstOrDefaultAsync();
        return cap > 0 && await db.Enrollments.CountAsync(e => e.SectionId == sectionId) >= cap;
    }

    /// <summary>Enrols (or moves into the section) — idempotent.</summary>
    public async Task EnrollAsync(int userId, int courseId, int? sectionId)
    {
        var e = await db.Enrollments.FirstOrDefaultAsync(x => x.UserId == userId && x.CourseId == courseId);
        if (e == null) db.Enrollments.Add(new Enrollment { UserId = userId, CourseId = courseId, SectionId = sectionId });
        else if (sectionId != null) e.SectionId = sectionId;
        await db.SaveChangesAsync();
    }

    // ------------------------------------------------------------------ personal invitations

    public record InviteBatch(int Created, int Enrolled, int Skipped);

    /// <summary>Invitations by email: one row per address (existing open invitations are reused), letters queued.</summary>
    public async Task<InviteBatch> InviteEmailsAsync(CourseEntity course, int? sectionId, IEnumerable<string> emails, string? message, int by, string lang, string baseUrl, string fromName)
    {
        var list = emails.Select(e => e.Trim().ToLowerInvariant()).Distinct().ToList();
        var users = await db.Users.Where(u => list.Contains(u.Email)).ToDictionaryAsync(u => u.Email);
        var enrolled = await db.Enrollments.Where(e => e.CourseId == course.Id && list.Contains(e.User.Email)).Select(e => e.User.Email).ToListAsync();
        var open = await db.CourseInvites.Where(i => i.CourseId == course.Id && list.Contains(i.Email)
            && (i.Status == CourseInvite.Sent || i.Status == CourseInvite.Opened || i.Status == CourseInvite.Registered)).Select(i => i.Email).ToListAsync();
        int created = 0, skipped = 0;
        foreach (var email in list)
        {
            if (enrolled.Contains(email) || open.Contains(email)) { skipped++; continue; }
            var u = users.GetValueOrDefault(email);
            if (u != null && u.Role != "student") { skipped++; continue; }
            db.CourseInvites.Add(new CourseInvite
            {
                CourseId = course.Id, SectionId = sectionId, Email = email, UserId = u?.Id, Token = RandomToken(),
                Status = u != null ? CourseInvite.Registered : CourseInvite.Sent, Message = Clip(message, 500), InvitedById = by,
                EmailQueuedAt = DateTime.UtcNow, Lang = lang, BaseUrl = baseUrl,
            });
            created++;
        }
        await db.SaveChangesAsync();
        foreach (var email in list.Where(e => users.ContainsKey(e) && !enrolled.Contains(e) && !open.Contains(e) && users[e].Role == "student"))
            await notifier.NotifyAsync(users[email].Id, "course_invite", new { from = fromName, course = course.Title, text = message ?? "" }, $"/Invites", $"invite:{course.Id}");
        return new(created, 0, skipped);
    }

    /// <summary>Students of whole groups: enrolled at once (enrollNow) or invited personally.</summary>
    public async Task<InviteBatch> InviteGroupsAsync(CourseEntity course, int? sectionId, IReadOnlyCollection<int> groupIds, bool enrollNow, string? message,
        int by, string lang, string baseUrl, string fromName)
    {
        var students = await db.Users.Where(u => u.Role == "student" && u.Status == "active" && u.GroupId != null && groupIds.Contains(u.GroupId.Value))
            .Select(u => new { u.Id, u.Email }).ToListAsync();
        if (!enrollNow)
        {
            var r = await InviteEmailsAsync(course, sectionId, students.Select(s => s.Email), message, by, lang, baseUrl, fromName);
            return r;
        }
        var already = (await db.Enrollments.Where(e => e.CourseId == course.Id).Select(e => e.UserId).ToListAsync()).ToHashSet();
        var added = 0;
        foreach (var s in students.Where(s => !already.Contains(s.Id)))
        {
            db.Enrollments.Add(new Enrollment { UserId = s.Id, CourseId = course.Id, SectionId = sectionId });
            added++;
        }
        await db.SaveChangesAsync();
        foreach (var s in students.Where(s => !already.Contains(s.Id)))
            await notifier.NotifyAsync(s.Id, "enrolled", new { from = fromName, course = course.Title }, $"/Student/CourseDetails/{course.Id}", $"enrolled:{course.Id}");
        // a section given after the fact moves students already in the course
        if (sectionId != null)
            await db.Enrollments.Where(e => e.CourseId == course.Id && e.SectionId == null && students.Select(s => s.Id).Contains(e.UserId))
                .ExecuteUpdateAsync(x => x.SetProperty(e => e.SectionId, sectionId));
        return new(0, added, students.Count - added);
    }

    /// <summary>Open invitations past their date become "expired" (run before showing the funnel).</summary>
    public Task ExpireAsync(int courseId) =>
        db.CourseInvites.Where(i => i.CourseId == courseId && i.ExpiresAt < DateTime.UtcNow
                && (i.Status == CourseInvite.Sent || i.Status == CourseInvite.Opened || i.Status == CourseInvite.Registered))
            .ExecuteUpdateAsync(s => s.SetProperty(i => i.Status, CourseInvite.Expired));

    public Task<CourseInvite?> FindByTokenAsync(string? token) =>
        string.IsNullOrEmpty(token) || token.Length > 40 ? Task.FromResult<CourseInvite?>(null)
            : db.CourseInvites.Include(i => i.Course).Include(i => i.Section).FirstOrDefaultAsync(i => i.Token == token);

    /// <summary>The letter's link was opened.</summary>
    public async Task MarkOpenedAsync(CourseInvite i)
    {
        if (i.Status == CourseInvite.Sent) i.Status = CourseInvite.Opened;
        i.OpenedAt ??= DateTime.UtcNow;
        await db.SaveChangesAsync();
    }

    public static bool IsOpen(CourseInvite i) => i.Status is CourseInvite.Sent or CourseInvite.Opened or CourseInvite.Registered && i.ExpiresAt > DateTime.UtcNow;

    /// <summary>Accept / decline a personal invitation: only the addressee (same email or same account) may answer.</summary>
    public async Task<bool> RespondAsync(CourseInvite i, User user, bool accept)
    {
        if (!IsOpen(i) || user.Role != "student") return false;
        if (!(i.UserId == user.Id || string.Equals(i.Email, user.Email, StringComparison.OrdinalIgnoreCase))) return false;
        if (accept)
        {
            if (i.Course.Status != "published") return false;
            await EnrollAsync(user.Id, i.CourseId, i.SectionId);
        }
        i.UserId = user.Id;
        i.Status = accept ? CourseInvite.Accepted : CourseInvite.Declined;
        i.RespondedAt = DateTime.UtcNow;
        await db.SaveChangesAsync();
        return true;
    }

    /// <summary>After sign-up / email confirmation: open invitations to this address now know the account.</summary>
    public Task MarkRegisteredAsync(User user) =>
        db.CourseInvites.Where(i => i.Email == user.Email && (i.Status == CourseInvite.Sent || i.Status == CourseInvite.Opened))
            .ExecuteUpdateAsync(s => s.SetProperty(i => i.Status, CourseInvite.Registered).SetProperty(i => i.UserId, user.Id));

    /// <summary>Joining through a public link also closes a personal invitation for the same course.</summary>
    private Task MarkAcceptedByEmailAsync(User user, int courseId) =>
        db.CourseInvites.Where(i => i.CourseId == courseId && i.Email == user.Email
                && (i.Status == CourseInvite.Sent || i.Status == CourseInvite.Opened || i.Status == CourseInvite.Registered))
            .ExecuteUpdateAsync(s => s.SetProperty(i => i.Status, CourseInvite.Accepted).SetProperty(i => i.UserId, user.Id).SetProperty(i => i.RespondedAt, DateTime.UtcNow));

    /// <summary>Teacher answers join requests from approval links.</summary>
    public async Task<int> DecideAsync(int courseId, IReadOnlyCollection<int> ids, bool approve)
    {
        var list = await db.CourseInvites.Include(i => i.Course).Where(i => i.CourseId == courseId && ids.Contains(i.Id) && i.Status == CourseInvite.Pending && i.UserId != null).ToListAsync();
        foreach (var i in list)
        {
            if (approve)
            {
                await EnrollAsync(i.UserId!.Value, courseId, i.SectionId);
                if (i.LinkId is int lid) await db.CourseInviteLinks.Where(l => l.Id == lid).ExecuteUpdateAsync(s => s.SetProperty(l => l.Uses, l => l.Uses + 1));
            }
            i.Status = approve ? CourseInvite.Accepted : CourseInvite.Rejected;
            i.RespondedAt = DateTime.UtcNow;
            await notifier.NotifyAsync(i.UserId!.Value, approve ? "join_approved" : "join_rejected", new { course = i.Course.Title }, approve ? $"/Student/CourseDetails/{courseId}" : "/Student/Courses");
        }
        await db.SaveChangesAsync();
        return list.Count;
    }

    /// <summary>Reminds open invitations — each at most once a day. Returns how many were queued.</summary>
    public async Task<int> RemindAsync(int courseId, IReadOnlyCollection<int>? ids)
    {
        var dayAgo = DateTime.UtcNow.AddDays(-1);
        var q = db.CourseInvites.Where(i => i.CourseId == courseId && i.ExpiresAt > DateTime.UtcNow
            && (i.Status == CourseInvite.Sent || i.Status == CourseInvite.Opened || i.Status == CourseInvite.Registered)
            && (i.RemindedAt == null || i.RemindedAt < dayAgo) && i.CreatedAt < dayAgo);
        if (ids is { Count: > 0 }) q = q.Where(i => ids.Contains(i.Id));
        return await q.ExecuteUpdateAsync(s => s.SetProperty(i => i.RemindedAt, DateTime.UtcNow).SetProperty(i => i.EmailQueuedAt, DateTime.UtcNow));
    }

    public record Funnel(int Sent, int Opened, int Registered, int Accepted, int Declined, int Expired, int Pending);

    public async Task<Funnel> FunnelAsync(int courseId)
    {
        var counts = await db.CourseInvites.Where(i => i.CourseId == courseId).GroupBy(i => i.Status)
            .Select(g => new { g.Key, N = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.N);
        int C(string s) => counts.GetValueOrDefault(s);
        // the funnel is cumulative: an accepted invitation was also sent, opened and registered
        var accepted = C(CourseInvite.Accepted);
        var registered = C(CourseInvite.Registered) + accepted + C(CourseInvite.Declined);
        var opened = C(CourseInvite.Opened) + registered;
        var sent = opened + C(CourseInvite.Sent) + C(CourseInvite.Expired);
        return new(sent, opened, registered, accepted, C(CourseInvite.Declined), C(CourseInvite.Expired), C(CourseInvite.Pending));
    }

    private static string? Clip(string? s, int n) => string.IsNullOrWhiteSpace(s) ? null : s.Trim().Length > n ? s.Trim()[..n] : s.Trim();
}

/// <summary>
/// Background sender of invitation letters (queued in CourseInvites.EmailQueuedAt). Sends in small batches so a whole
/// faculty can be invited at once without blocking the teacher's request; failures are retried on the next pass.
/// </summary>
public class InviteMailer(IServiceScopeFactory scopes, ILogger<InviteMailer> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stop)
    {
        while (!stop.IsCancellationRequested)
        {
            try { await SendBatchAsync(stop); }
            catch (Exception ex) when (ex is not OperationCanceledException) { log.LogError(ex, "Invitation mailer pass failed"); }
            try { await Task.Delay(TimeSpan.FromSeconds(10), stop); } catch (OperationCanceledException) { }
        }
    }

    public async Task<int> SendBatchAsync(CancellationToken stop = default)
    {
        using var scope = scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var mail = scope.ServiceProvider.GetRequiredService<EmailSender>();
        var content = scope.ServiceProvider.GetRequiredService<ContentText>();
        var batch = await db.CourseInvites.Include(i => i.Course).Where(i => i.EmailQueuedAt != null && i.EmailQueuedAt <= DateTime.UtcNow).OrderBy(i => i.EmailQueuedAt).Take(25).ToListAsync(stop);
        if (batch.Count == 0) return 0;
        var inviters = await db.Users.Where(u => batch.Select(b => b.InvitedById).Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => (u.FirstName + " " + u.LastName).Trim(), stop);
        var platform = PlatformSettings.Current.PlatformName;
        foreach (var i in batch)
        {
            string T(string ru, string kk, string en) => i.Lang == "kk" ? kk : i.Lang == "en" ? en : ru;
            var from = inviters.GetValueOrDefault(i.InvitedById, platform);
            var title = content.X(i.Course.Title, i.Lang);
            var link = $"{i.BaseUrl.TrimEnd('/')}/join/i/{i.Token}";
            var reminder = i.RemindedAt != null;
            var subject = reminder ? T($"Напоминание: приглашение на курс «{title}»", $"Еске салу: «{title}» курсына шақыру", $"Reminder: invitation to “{title}”")
                : T($"Приглашение на курс «{title}»", $"«{title}» курсына шақыру", $"Invitation to “{title}”");
            var intro = T($"{from} приглашает вас на курс «{title}» на платформе {platform}.", $"{from} сізді {platform} платформасындағы «{title}» курсына шақырады.", $"{from} invites you to the course “{title}” on {platform}.");
            var how = T("Нажмите на ссылку, чтобы принять приглашение (если аккаунта ещё нет — сначала зарегистрируйтесь, курс откроется сразу после этого):",
                "Шақыруды қабылдау үшін сілтемені басыңыз (аккаунт болмаса — алдымен тіркеліңіз, курс бірден ашылады):",
                "Open the link to accept the invitation (no account yet? sign up first — the course opens right after):");
            static string E(string s) => System.Net.WebUtility.HtmlEncode(s);
            try
            {
                await mail.SendAsync(i.Email, subject,
                    $@"<div style=""font-family:Arial,sans-serif;font-size:15px;color:#1f2937""><p>{E(intro)}</p>{(i.Message is { Length: > 0 } m ? $@"<p style=""white-space:pre-wrap"">{E(m)}</p>" : "")}<p>{E(how)}</p><p><a href=""{E(link)}"" style=""display:inline-block;padding:10px 18px;background:#7c3aed;color:#fff;border-radius:10px;text-decoration:none"">{E(T("Принять приглашение", "Шақыруды қабылдау", "Accept invitation"))}</a></p><p style=""color:#6b7280;font-size:13px"">{E(link)}</p></div>",
                    $"{intro}\n\n{(i.Message is { Length: > 0 } m2 ? m2 + "\n\n" : "")}{how}\n{link}\n\n— {platform}");
                i.EmailQueuedAt = null;
            }
            catch (Exception ex)
            {
                log.LogError(ex, "Invitation email to {Email} failed", i.Email);
                i.EmailQueuedAt = DateTime.UtcNow.AddMinutes(5);   // retry later, after the rest of the queue
            }
        }
        await db.SaveChangesAsync(stop);
        return batch.Count;
    }
}
