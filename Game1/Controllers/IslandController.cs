using System.Security.Claims;
using Game1.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Game1.Controllers;

/// <summary>"Island life": the player's own island, restored with Stars earned in match-3.</summary>
[Authorize(Roles = "student,admin")]
public class IslandController(IslandService island) : Controller
{
    private int MyId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    [HttpGet("/Island")]
    public async Task<IActionResult> Index() => View(await island.StateAsync(MyId));

    /// <summary>Buys the next step of a place; the reply drives the animation (or the page reloads without JS).</summary>
    [HttpPost("/Island/Restore"), ValidateAntiForgeryToken, EnableRateLimiting("games")]
    public async Task<IActionResult> Restore(string location)
    {
        var r = await island.RestoreAsync(MyId, location);
        if (Request.Headers.Accept.ToString().Contains("application/json")) return r.Ok ? Json(r) : Conflict(r);
        return Redirect("/Island");
    }
}
