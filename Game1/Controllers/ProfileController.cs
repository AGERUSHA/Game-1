using System.Security.Claims;
using Game1.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Game1.Controllers;

[Authorize]
public class ProfileController(IEduDataService data, GameService games) : Controller
{
    public async Task<IActionResult> Index()
    {
        if (User.IsInRole("student") && int.TryParse(User.FindFirstValue(System.Security.Claims.ClaimTypes.NameIdentifier), out var me))
        {
            ViewData["GameStats"] = await games.StatsAsync(me);
            ViewData["GameActivity"] = await games.ActivityAsync(me);
        }
        return View(data);
    }
}
