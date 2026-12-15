using System.Text.Encodings.Web;
using System.Text.Unicode;
using Game1.Data;
using Game1.Models;
using Game1.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.ResponseCompression;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.WebEncoders;
using System.Threading.RateLimiting;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddControllersWithViews();
builder.Services.AddHttpContextAccessor();

// Behind a tunnel or reverse proxy the request reaches us as plain http, so Google / Microsoft
// sign-in would be sent a "http://…/signin-google" callback and reject it. Trusting the proxy's
// X-Forwarded-* headers keeps the public https address in generated URLs.
// The app is reachable only through localhost and that proxy, so no allow-list is needed here.
builder.Services.Configure<ForwardedHeadersOptions>(o =>
{
    o.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto | ForwardedHeaders.XForwardedHost;
    o.KnownIPNetworks.Clear();
    o.KnownProxies.Clear();
});

// Compress HTML and text assets (lucide.min.js 356 KB -> ~75 KB). A published build serves css/js already
// compressed by MapStaticAssets (Content-Encoding set), which this middleware leaves alone; `dotnet run` does not.
builder.Services.AddResponseCompression(o =>
{
    o.EnableForHttps = true;
    o.Providers.Add<BrotliCompressionProvider>();
    o.Providers.Add<GzipCompressionProvider>();
    o.MimeTypes = ["text/html; charset=utf-8", "text/html", "text/css", "text/javascript", "application/javascript",
        "application/json", "application/manifest+json", "image/svg+xml"];
});

// Output Cyrillic / Kazakh text as-is instead of HTML entities.
builder.Services.Configure<WebEncoderOptions>(o => o.TextEncoderSettings = new TextEncoderSettings(UnicodeRanges.All));

// UI language (KZ / RU / EN) — stored in a cookie, RU by default.
builder.Services.AddScoped<LangService>();
// Content language of each course, kept apart from the UI language (Services/CourseLang).
builder.Services.AddScoped<CourseLang>();

// All platform data comes from SQL Server (Services/SqlEduDataService).
builder.Services.AddScoped<IEduDataService, SqlEduDataService>();

// Student actions on courses: enrol, complete lessons, rate, bookmark.
builder.Services.AddScoped<CourseStore>();
// Who may see / do what: teaching scope, curators, class leaders, deans, the Admin → Roles matrix (Services/AccessService).
builder.Services.AddScoped<AccessService>();
// Course invitations (links, codes, email, whole groups) and their background mailer (Services/InviteService).
builder.Services.AddScoped<InviteService>();
// Learning figures for faculties, curated groups and class leaders (Services/CohortStats).
builder.Services.AddScoped<CohortStats>();
// "Teach Mysykai": the kitten's own model (BKT + ML.NET classifier, App_Data/ml) and the game around it.
builder.Services.AddSingleton<ExplanationClassifier>();
builder.Services.AddScoped<TeachService>();
// Real-time party games: SignalR hub, rooms in memory with a phase ticker, tournaments (Hubs/GameHub, Services/Party*).
builder.Services.AddSignalR(o => { o.MaximumReceiveMessageSize = 64 * 1024; o.EnableDetailedErrors = builder.Environment.IsDevelopment(); });
builder.Services.AddSingleton<PartyRooms>();
builder.Services.AddSingleton<Matchmaker>();
builder.Services.AddHostedService<PartyTicker>();
builder.Services.AddHostedService<Housekeeping>();
builder.Services.AddSingleton<PresenceFeed>();
builder.Services.AddHostedService(sp => sp.GetRequiredService<PresenceFeed>());
builder.Services.AddScoped<TournamentService>();
builder.Services.AddSingleton<InviteMailer>();
builder.Services.AddHostedService(sp => sp.GetRequiredService<InviteMailer>());
builder.Services.AddScoped<CourseStudio>();
builder.Services.AddSingleton<AiTutor>();
builder.Services.AddSingleton<ContentText>();
// Tests (answers checked on the server) and assignment hand-in (files in App_Data, not wwwroot).
builder.Services.AddScoped<TestStore>();
// XP / levels / achievements / quests / shop, notifications, flashcards and focus sessions.
builder.Services.AddScoped<Notifier>();
builder.Services.AddScoped<Progression>();
builder.Services.AddScoped<StudyStore>();
builder.Services.AddScoped<AssignmentStore>();

// Game zone catalog (hub cards, game of the day).
builder.Services.AddScoped<GameCatalog>();
// Game rounds, server-side game XP and game statistics (Services/GameService).
builder.Services.AddScoped<GameService>();
builder.Services.AddScoped<IslandService>();
builder.Services.AddScoped<WalletService>();
builder.Services.AddScoped<WorldService>();
builder.Services.AddScoped<FriendService>();

// Admin audit log (Admin → Audit). Platform settings live in the static PlatformSettings, loaded below.
builder.Services.AddScoped<AuditLog>();
builder.Services.AddSingleton<TwoFactor>();
// Secret links for calendar subscriptions (Student → Calendar → Subscribe).
builder.Services.AddSingleton<CalendarFeedTokens>();
// Teacher reports and exports (Teacher → Reports).
builder.Services.AddScoped<ReportBuilder>();
// /health and the admin "System status" card (Services/SystemHealth).
builder.Services.AddEduHealthChecks();

// SQL Server: users / accounts.
builder.Services.AddDbContext<AppDbContext>(o =>
    o.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));

// Passwords are stored only as salted PBKDF2 hashes.
builder.Services.AddScoped<IPasswordHasher<User>, PasswordHasher<User>>();

// "Forgot password": signed one-hour links, sent by email (SMTP from user-secrets).
builder.Services.AddSingleton<PasswordResetTokens>();
// 6-digit codes by email: confirm the address after sign-up, reset a forgotten password.
builder.Services.AddScoped<EmailCodes>();
builder.Services.AddScoped<EmailSender>();

// Brute-force / spam protection for sign-in, sign-up and password reset forms:
// at most 60 submissions per minute from one IP address (a whole class behind one campus NAT fits),
// then "429 Too many requests". Guessing one account's password is stopped separately (User.FailedLogins / LockoutEnd).
builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    o.AddPolicy("auth", ctx => RateLimitPartition.GetFixedWindowLimiter(
        ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 60, Window = TimeSpan.FromMinutes(1) }));
    // Game rounds: a round takes at least a few seconds, so 40 starts / finishes a minute per user is plenty.
    o.AddPolicy("games", ctx => RateLimitPartition.GetFixedWindowLimiter(
        ctx.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ?? ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 40, Window = TimeSpan.FromMinutes(1) }));
});

// Cookie-based sign-in.
var auth = builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme);
auth.AddCookie(o =>
    {
        o.LoginPath = "/Account/Login";
        o.LogoutPath = "/Account/Logout";
        o.AccessDeniedPath = "/Account/Denied";
        o.Cookie.HttpOnly = true;
        o.Cookie.SameSite = SameSiteMode.Lax;
        o.ExpireTimeSpan = TimeSpan.FromDays(14);
        o.SlidingExpiration = true;

        // On every request re-check the account in the database:
        // a blocked / deleted user, one whose role was changed, or whose sessions an admin ended, is signed out immediately.
        o.Events.OnValidatePrincipal = async ctx =>
        {
            var db = ctx.HttpContext.RequestServices.GetRequiredService<AppDbContext>();
            var id = ctx.Principal?.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
            var role = ctx.Principal?.FindFirst(System.Security.Claims.ClaimTypes.Role)?.Value;
            // Cookies issued before the claim existed count as version 0.
            var version = int.TryParse(ctx.Principal?.FindFirst(UserSession.SessionClaim)?.Value, out var v) ? v : 0;
            var user = int.TryParse(id, out var uid) ? await db.Users.FindAsync(uid) : null;
            if (user == null || user.Status != "active" || user.Role != role || user.SessionVersion != version)
            {
                ctx.RejectPrincipal();
                await ctx.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            }
            else if (Presence.Touch(user.Id))   // "online" for friends lists; friends hear about it live
                _ = ctx.HttpContext.RequestServices.GetRequiredService<PresenceFeed>().AnnounceAsync(user.Id, true);
        };
    });

// Google / Microsoft sign-in. Each provider is enabled only when its keys are configured
// (user-secrets: Authentication:Google:ClientId / ClientSecret, Authentication:Microsoft:ClientId / ClientSecret).
// The provider result goes to a short-lived "External" cookie; AccountController then maps it to a local account.
auth.AddCookie(AuthSchemes.External, o =>
{
    o.Cookie.Name = ".Game1.External";
    o.ExpireTimeSpan = TimeSpan.FromMinutes(10);
});
if (builder.Configuration["Authentication:Google:ClientId"] is { Length: > 0 } googleId)
    auth.AddGoogle(o =>
    {
        o.SignInScheme = AuthSchemes.External;
        o.ClientId = googleId;
        o.ClientSecret = builder.Configuration["Authentication:Google:ClientSecret"]!;
        // Google says whether it verified the address; invited accounts are linked only when it did (AccountController).
        o.ClaimActions.MapJsonKey("email_verified", "email_verified");
        UseHttpFriendlyCorrelationCookie(o);
    });
if (builder.Configuration["Authentication:Microsoft:ClientId"] is { Length: > 0 } msId)
    auth.AddMicrosoftAccount(o =>
    {
        o.SignInScheme = AuthSchemes.External;
        o.ClientId = msId;
        o.ClientSecret = builder.Configuration["Authentication:Microsoft:ClientSecret"]!;
        UseHttpFriendlyCorrelationCookie(o);
    });

var app = builder.Build();

// Daily Cup board secret (WorldService.CupSeed): from config, or a random key kept in App_Data (not in git)
{
    var secret = builder.Configuration["World:CupSecret"];
    if (!string.IsNullOrEmpty(secret)) WorldService.CupKey = System.Text.Encoding.UTF8.GetBytes(secret);
    else
    {
        var file = Path.Combine(app.Environment.ContentRootPath, "App_Data", "cup.key");
        if (!File.Exists(file)) { Directory.CreateDirectory(Path.GetDirectoryName(file)!); File.WriteAllBytes(file, System.Security.Cryptography.RandomNumberGenerator.GetBytes(32)); }
        WorldService.CupKey = File.ReadAllBytes(file);
    }
}

// The provider redirects back with a top-level GET, so a Lax cookie is sent; the default
// (SameSite=None + Secure) is dropped by browsers on plain http://localhost → "Correlation failed".
static void UseHttpFriendlyCorrelationCookie(Microsoft.AspNetCore.Authentication.RemoteAuthenticationOptions o)
{
    o.CorrelationCookie.SameSite = SameSiteMode.Lax;
    o.CorrelationCookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
}

// Create / upgrade the database (EF migrations) and make sure an administrator exists.
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    db.Database.Migrate();
    PlatformSettings.Load(db);   // admin settings → memory
    CourseSeed.Run(db);   // demo catalog on an empty database
    TestSeed.Run(db);     // quizzes and assignments for the demo test / assignment lessons
    DeckSeed.Run(db);     // flashcard decks for the demo courses

    // Admin credentials come from user-secrets / environment (SeedAdmin:Email, SeedAdmin:Password),
    // never from source code.
    var adminEmail = builder.Configuration["SeedAdmin:Email"]?.Trim().ToLowerInvariant();
    var adminPassword = builder.Configuration["SeedAdmin:Password"];
    if (!string.IsNullOrEmpty(adminEmail) && !string.IsNullOrEmpty(adminPassword)
        && !db.Users.Any(u => u.Role == "admin"))
    {
        var admin = new User { FirstName = "Admin", LastName = "", Email = adminEmail, Role = "admin", EmailConfirmed = true };
        admin.PasswordHash = scope.ServiceProvider.GetRequiredService<IPasswordHasher<User>>().HashPassword(admin, adminPassword);
        db.Users.Add(admin);
        db.SaveChanges();
    }
}

// Configure the HTTP request pipeline.
// First, so every later middleware sees the caller's real scheme and host.
app.UseForwardedHeaders();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

app.UseResponseCompression();

// Basic hardening headers: no MIME sniffing, no framing by other sites (clickjacking), no full URLs leaking to other
// sites, and the microphone only for this site (voice chat of party games); camera / geolocation are never used.
app.Use((ctx, next) =>
{
    var h = ctx.Response.Headers;
    h["X-Content-Type-Options"] = "nosniff";
    h["X-Frame-Options"] = "SAMEORIGIN";
    h["Referrer-Policy"] = "strict-origin-when-cross-origin";
    h["Permissions-Policy"] = "microphone=(self), camera=(), geolocation=(), payment=()";
    return next();
});

// Friendly 404 / 403 pages (Views/Shared/Error.cshtml).
app.UseStatusCodePagesWithReExecute("/Home/Status/{0}");

app.UseHttpsRedirection();
app.UseRouting();
app.UseRateLimiter();

app.UseAuthentication();
app.UseAuthorization();

app.MapStaticAssets();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

app.MapHub<Game1.Hubs.GameHub>("/hubs/game");

// Health for load balancers / uptime monitors: overall status for everyone, each check only for an admin.
app.MapHealthChecks("/health", new Microsoft.AspNetCore.Diagnostics.HealthChecks.HealthCheckOptions
{
    ResultStatusCodes =
    {
        [Microsoft.Extensions.Diagnostics.HealthChecks.HealthStatus.Healthy] = StatusCodes.Status200OK,
        [Microsoft.Extensions.Diagnostics.HealthChecks.HealthStatus.Degraded] = StatusCodes.Status200OK,
        [Microsoft.Extensions.Diagnostics.HealthChecks.HealthStatus.Unhealthy] = StatusCodes.Status503ServiceUnavailable,
    },
    ResponseWriter = (ctx, r) => ctx.User.IsInRole("admin")
        ? SystemHealth.WriteJson(ctx, r)
        : ctx.Response.WriteAsJsonAsync(new { status = r.Status.ToString() }),
});

app.Run();
