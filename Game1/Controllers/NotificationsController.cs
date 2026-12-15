using System.Security.Claims;
using Game1.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Game1.Controllers;

/// <summary>Notification center (all roles).</summary>
[Authorize]
public class NotificationsController(IEduDataService data, Notifier notifier) : Controller
{
    private int MyId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    public IActionResult Index() => View(data.GetNotificationFeed());

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ReadAll(string? returnUrl)
    {
        await notifier.ReadAllAsync(MyId);
        return Url.IsLocalUrl(returnUrl) ? LocalRedirect(returnUrl) : RedirectToAction(nameof(Index));
    }

    /// <summary>Marks the notification read and follows its link.</summary>
    public async Task<IActionResult> Open(int id)
    {
        var href = await notifier.OpenAsync(MyId, id);
        return Url.IsLocalUrl(href) ? LocalRedirect(href) : RedirectToAction(nameof(Index));
    }
}
