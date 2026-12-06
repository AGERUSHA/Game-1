using Game1.Models;
using Game1.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Game1.Controllers
{
    public class HomeController(IEduDataService data, Game1.Data.AppDbContext db, GameCatalog games) : Controller
    {
        // Landing page: the gamification card shows the visitor's own stats once signed in, sample figures before that.
        public IActionResult Index()
        {
            ViewData["Student"] = User.Identity?.IsAuthenticated == true ? data.GetStudent()
                : new UserProfile("", "", "", "student", "", Xp: 1250, Level: 8, LevelStartXp: 1000, NextLevelXp: 1500,
                    Courses: 0, AverageScore: 0, Streak: 7, CompletedCourses: 0, Certificates: 0);
            // Real platform figures for the stats strip (no invented numbers).
            ViewData["Figures"] = (db.Users.Count(u => u.Role == "student"), db.Courses.Count(c => c.Status == "published"),
                db.Users.Count(u => u.Role == "teacher" && u.Status == "active"), games.All().Count);
            return View();
        }

        // Design System reference page — a developer tool, so administrators only
        [Authorize(Roles = "admin")]
        public IActionResult DesignSystem() => View();

        public IActionResult Privacy()
        {
            return View();
        }

        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Error()
        {
            Response.StatusCode = 500;
            return View(new ErrorViewModel { RequestId = System.Diagnostics.Activity.Current?.Id ?? HttpContext.TraceIdentifier });
        }

        /// <summary>Friendly page for 404 / 403 / … (UseStatusCodePagesWithReExecute).</summary>
        [Route("/Home/Status/{code:int}")]
        public IActionResult Status(int code) =>
            View("Error", new ErrorViewModel { StatusCode = code, RequestId = HttpContext.TraceIdentifier });
    }
}
