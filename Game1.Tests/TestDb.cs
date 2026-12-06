using System.Security.Claims;
using Game1.Data;
using Game1.Models;
using Microsoft.AspNetCore.Http;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Game1.Tests;

/// <summary>A fresh in-memory SQLite database with the app's model for each test (the real app uses SQL Server).</summary>
public sealed class TestDb : IDisposable
{
    private readonly SqliteConnection conn;
    public AppDbContext Db { get; }

    public TestDb()
    {
        conn = new SqliteConnection("DataSource=:memory:");
        conn.Open();
        Db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(conn).Options);
        Db.Database.EnsureCreated();
    }

    public AppDbContext NewContext() => new(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(conn).Options);

    public User AddUser(string email, string role = "student", int? groupId = null)
    {
        var u = new User { Email = email, FirstName = email.Split('@')[0], LastName = "T", Role = role, EmailConfirmed = true, GroupId = groupId };
        Db.Users.Add(u);
        Db.SaveChanges();
        return u;
    }

    public CourseEntity AddCourse(int? teacherId, string status = "published")
    {
        var c = new CourseEntity { Title = "Course " + Guid.NewGuid().ToString("N")[..6], TeacherId = teacherId, Status = status };
        Db.Courses.Add(c);
        Db.SaveChanges();
        return c;
    }

    /// <summary>An HttpContext accessor signed in as this user (for services that read the current user).</summary>
    public static IHttpContextAccessor As(User? u)
    {
        var ctx = new DefaultHttpContext();
        if (u != null)
            ctx.User = new ClaimsPrincipal(new ClaimsIdentity(
            [
                new Claim(ClaimTypes.NameIdentifier, u.Id.ToString()),
                new Claim(ClaimTypes.Role, u.Role),
                new Claim(ClaimTypes.Email, u.Email),
            ], "test"));
        return new FixedAccessor { HttpContext = ctx };
    }

    /// <summary>HttpContextAccessor keeps one context per async flow; tests need several users side by side.</summary>
    private sealed class FixedAccessor : IHttpContextAccessor { public HttpContext? HttpContext { get; set; } }

    public void Dispose()
    {
        Db.Dispose();
        conn.Dispose();
    }
}
