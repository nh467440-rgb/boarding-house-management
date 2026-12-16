using BaiCuoiKy.Models;
using BaiCuoiKy.Models.ViewModel;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace BaiCuoiKy.Controllers
{
    [Authorize]
    public class FavoriteController : Controller
    {
        private readonly AppDbContext _context;

        public FavoriteController(AppDbContext context)
        {
            _context = context;
        }

        [HttpGet]
        public async Task<IActionResult> Index()
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrEmpty(userId))
            {
                return RedirectToAction("Login", "Account");
            }

            var rooms = await _context.Favorites
                .Where(f => f.UserId == userId)
                .Include(f => f.Tro)
                    .ThenInclude(t => t.AnhPhongs)
                .Include(f => f.Tro)
                    .ThenInclude(t => t.Category)
                .Select(f => f.Tro)
                .Where(t => t != null && !t.IsDeleted)
                .OrderByDescending(t => t.NgayDang)
                .ToListAsync();

            return View(rooms);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ToggleFavorite(int troId)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrEmpty(userId))
            {
                return RedirectToAction("Login", "Account");
            }

            var tro = await _context.Tros.FirstOrDefaultAsync(t => t.Id == troId && !t.IsDeleted);
            if (tro == null) return NotFound();

            var fav = await _context.Favorites
                .FirstOrDefaultAsync(f => f.TroId == troId && f.UserId == userId);

            if (fav != null)
            {
                _context.Favorites.Remove(fav);
            }
            else
            {
                _context.Favorites.Add(new Favorite { TroId = troId, UserId = userId });
            }

            await _context.SaveChangesAsync();

            var referer = Request.Headers["Referer"].ToString();
            if (!string.IsNullOrWhiteSpace(referer))
            {
                return Redirect(referer);
            }

            return RedirectToAction(nameof(Index));
        }
    }
}
