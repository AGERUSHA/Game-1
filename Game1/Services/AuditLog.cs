using System.Security.Claims;
using Game1.Data;
using Game1.Models;

namespace Game1.Services;

/// <summary>
/// Writes the audit log shown in Admin → Audit. The actor and IP are taken from the current request
/// unless given (sign-in pages log the typed email, since nobody is signed in yet).
/// </summary>
public class AuditLog(AppDbContext db, IHttpContextAccessor http, ILogger<AuditLog> log)
{
    public async Task LogAsync(string kind, string action, string? detail = null, string? actorEmail = null, int? actorId = null, bool alert = false)
    {
        var ctx = http.HttpContext;
        var user = ctx?.User;
        if (actorId == null && int.TryParse(user?.FindFirstValue(ClaimTypes.NameIdentifier), out var id)) actorId = id;
        actorEmail ??= user?.FindFirstValue(ClaimTypes.Email);
        try
        {
            db.AuditEvents.Add(new AuditEvent
            {
                Kind = kind,
                Action = action,
                Detail = Cut(detail, 500),
                ActorId = actorId,
                ActorEmail = Cut(actorEmail, 256),
                Ip = Cut(ctx?.Connection.RemoteIpAddress?.ToString(), 64),
                Alert = alert,
            });
            await db.SaveChangesAsync();
        }
        catch (Exception ex) { log.LogError(ex, "Audit write failed: {Action}", action); }   // never break the action being logged
    }

    private static string? Cut(string? s, int max) => s is { Length: > 0 } ? (s.Length > max ? s[..max] : s) : null;
}
