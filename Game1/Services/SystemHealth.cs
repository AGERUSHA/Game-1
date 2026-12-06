using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Game1.Services;

/// <summary>
/// Health checks behind <c>/health</c> and the "System status" card on the admin dashboard:
/// database, AI provider, SMTP, free disk space and the uploads folder. "Degraded" means the platform works
/// but a feature is off (no AI key, letters only go to the log); "Unhealthy" means something is broken.
/// </summary>
public static class SystemHealth
{
    public const string Ai = "ai", Smtp = "smtp", Disk = "disk", Uploads = "uploads", Database = "database";

    public static IHealthChecksBuilder AddEduHealthChecks(this IServiceCollection services) =>
        services.AddHealthChecks()
            .AddDbContextCheck<Data.AppDbContext>(Database)
            .AddCheck<AiCheck>(Ai)
            .AddCheck<SmtpCheck>(Smtp)
            .AddCheck<DiskCheck>(Disk)
            .AddCheck<UploadsCheck>(Uploads);

    /// <summary>Last report, so the dashboard can show when it was taken without re-running every check.</summary>
    public static (HealthReport Report, DateTime At)? Last { get; private set; }

    /// <summary>Runs every check (cached for 30 seconds — the admin dashboard is opened often).</summary>
    public static async Task<(HealthReport Report, DateTime At)> RunAsync(HealthCheckService service)
    {
        if (Last is { } l && DateTime.UtcNow - l.At < TimeSpan.FromSeconds(30)) return l;
        var r = await service.CheckHealthAsync();
        Last = (r, DateTime.UtcNow);
        return Last.Value;
    }

    /// <summary>JSON for /health: overall status plus each check (no secrets, no exception text).</summary>
    public static Task WriteJson(HttpContext ctx, HealthReport r)
    {
        Last = (r, DateTime.UtcNow);
        ctx.Response.ContentType = "application/json; charset=utf-8";
        return ctx.Response.WriteAsJsonAsync(new
        {
            status = r.Status.ToString(),
            totalMs = (int)r.TotalDuration.TotalMilliseconds,
            checks = r.Entries.ToDictionary(e => e.Key, e => new { status = e.Value.Status.ToString(), description = e.Value.Description, ms = (int)e.Value.Duration.TotalMilliseconds }),
        });
    }

    private sealed class AiCheck(AiTutor ai) : IHealthCheck
    {
        public Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken ct = default) =>
            Task.FromResult(ai.IsConfigured ? HealthCheckResult.Healthy(ai.Provider) : HealthCheckResult.Degraded("no API key"));
    }

    private sealed class SmtpCheck(EmailSender mail) : IHealthCheck
    {
        public Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken ct = default) =>
            Task.FromResult(mail.IsConfigured ? HealthCheckResult.Healthy("configured") : HealthCheckResult.Degraded("letters go to the log"));
    }

    private sealed class DiskCheck(IWebHostEnvironment env) : IHealthCheck
    {
        public Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken ct = default)
        {
            try
            {
                var d = new DriveInfo(Path.GetPathRoot(env.ContentRootPath)!);
                if (!d.IsReady) return Task.FromResult(HealthCheckResult.Unhealthy("not ready"));
                var data = new Dictionary<string, object> { ["freeBytes"] = d.AvailableFreeSpace, ["totalBytes"] = d.TotalSize };
                var text = $"{d.AvailableFreeSpace / 1073741824.0:0.#} / {d.TotalSize / 1073741824.0:0} GB";
                return Task.FromResult(d.AvailableFreeSpace < d.TotalSize / 20 ? HealthCheckResult.Unhealthy(text, data: data)
                    : d.AvailableFreeSpace < d.TotalSize / 10 ? HealthCheckResult.Degraded(text, data: data) : HealthCheckResult.Healthy(text, data));
            }
            catch (Exception) { return Task.FromResult(HealthCheckResult.Degraded("unknown")); }
        }
    }

    private sealed class UploadsCheck(IWebHostEnvironment env) : IHealthCheck
    {
        public Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken ct = default)
        {
            try
            {
                var dir = Path.Combine(env.ContentRootPath, "App_Data", "submissions");
                Directory.CreateDirectory(dir);
                var probe = Path.Combine(dir, $".probe-{Guid.NewGuid():N}");
                File.WriteAllText(probe, "ok");
                File.Delete(probe);
                return Task.FromResult(HealthCheckResult.Healthy("writable"));
            }
            catch (Exception) { return Task.FromResult(HealthCheckResult.Unhealthy("not writable")); }
        }
    }
}
