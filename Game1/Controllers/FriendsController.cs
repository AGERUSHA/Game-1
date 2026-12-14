using System.Security.Claims;
using Game1.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Game1.Controllers;

/// <summary>Friends of a student: search, requests, block, invites to a party room and visits to a friend's island.</summary>
[Authorize(Roles = "student,admin")]
public class FriendsController(FriendService friends, IslandService island, PartyRooms rooms, LangService L) : Controller
{
    private int MyId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    public record PageModel(FriendService.Overview Overview, List<FriendService.Relation> Found, string? Query, string? RoomCode, string? RoomGame);

    [HttpGet("/Friends")]
    public async Task<IActionResult> Index(string? q)
    {
        string? code = null, game = null;
        if (rooms.RoomOf(MyId) is { } c && rooms.Get(c) is { Status: "lobby" } r) { code = r.Code; game = r.GameId; }
        return View(new PageModel(await friends.OverviewAsync(MyId), await friends.SearchAsync(MyId, q), q, code, game));
    }

    private IActionResult Done(string? error, string? q = null)
    {
        TempData[error == null ? "Success" : "Error"] = error switch
        {
            null => L.T("Готово.", "Дайын.", "Done."),
            "blocked" => L.T("Этот студент недоступен.", "Бұл студент қолжетімсіз.", "This student isn't available."),
            "exists" => L.T("Заявка уже есть.", "Өтінім бұрыннан бар.", "There is already a request."),
            "limit" => L.T("Слишком много заявок или друзей.", "Өтінім не дос тым көп.", "Too many requests or friends."),
            "friend" => L.T("Это можно только с друзьями.", "Мұны тек достармен жасауға болады.", "Only possible with friends."),
            _ => L.T("Не получилось.", "Болмады.", "That didn't work."),
        };
        return Redirect(string.IsNullOrEmpty(q) ? "/Friends" : "/Friends?q=" + Uri.EscapeDataString(q));
    }

    [HttpPost("/Friends/SendRequest"), ValidateAntiForgeryToken, EnableRateLimiting("games")]
    public async Task<IActionResult> SendRequest(int id, string? q) => Done(await friends.RequestAsync(MyId, id), q);

    [HttpPost("/Friends/Accept"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Accept(int id) => Done(await friends.AcceptAsync(MyId, id));

    [HttpPost("/Friends/Decline"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Decline(int id) => Done(await friends.DeclineAsync(MyId, id));

    [HttpPost("/Friends/Remove"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Remove(int id) => Done(await friends.RemoveAsync(MyId, id));

    [HttpPost("/Friends/Block"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Block(int id, string? q) => Done(await friends.BlockAsync(MyId, id), q);

    [HttpPost("/Friends/Unblock"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Unblock(int id) => Done(await friends.UnblockAsync(MyId, id));

    /// <summary>Invites a friend into the lobby I'm sitting in.</summary>
    [HttpPost("/Friends/Invite"), ValidateAntiForgeryToken, EnableRateLimiting("games")]
    public async Task<IActionResult> Invite(int id)
    {
        if (rooms.RoomOf(MyId) is not { } c || rooms.Get(c) is not { Status: "lobby" } r) return Done("room");
        return Done(await friends.InviteAsync(MyId, id, r.Code, r.GameId));
    }

    /// <summary>A friend's island, read-only, with a like.</summary>
    [HttpGet("/Island/Visit/{id:int}")]
    public async Task<IActionResult> Visit(int id)
    {
        if (id == MyId) return Redirect("/Island");
        if (!await friends.AreFriendsAsync(MyId, id)) return NotFound();
        var (likes, liked) = await friends.LikesAsync(id, MyId);
        ViewData["OwnerId"] = id;
        ViewData["OwnerName"] = (await friends.OverviewAsync(MyId)).Friends.FirstOrDefault(f => f.Id == id)?.Name ?? "";
        ViewData["Likes"] = likes;
        ViewData["Liked"] = liked;
        return View("~/Views/Island/Index.cshtml", await island.StateAsync(id));
    }

    [HttpPost("/Island/Like/{id:int}"), ValidateAntiForgeryToken, EnableRateLimiting("games")]
    public async Task<IActionResult> Like(int id)
    {
        var (error, _, _) = await friends.ToggleLikeAsync(MyId, id);
        return error == null ? Redirect($"/Island/Visit/{id}") : NotFound();
    }
}
