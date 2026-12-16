using BaiCuoiKy.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace BaiCuoiKy.Controllers
{
    [Authorize(Roles = "Khachthue")]
    public class KhachThongBaoController : Controller
    {
        private readonly AppDbContext _context;

        public KhachThongBaoController(AppDbContext context)
        {
            _context = context;
        }

        private void SetLayout(string name = "Khách thuê")
        {
            ViewBag.UserName = name;
            ViewBag.UserRole = "Khách thuê";
            ViewBag.UserInitials = "KT";
            ViewBag.ActiveSection = "khach-thongbao";
        }

        public async Task<IActionResult> Index()
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrEmpty(userId)) return RedirectToAction("Login", "Account");

            var khach = await _context.KhachThues.AsNoTracking().FirstOrDefaultAsync(k => k.UserId == userId);
            SetLayout(khach?.HoTen ?? User.Identity?.Name ?? "Khách thuê");

            var notifications = await _context.Notifications
                .Where(n => n.UserId == userId)
                .OrderByDescending(n => n.CreatedAt)
                .ToListAsync();

            return View(notifications);
        }

        public async Task<IActionResult> Read(int id)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrEmpty(userId)) return RedirectToAction("Login", "Account");

            var notification = await _context.Notifications
                .FirstOrDefaultAsync(n => n.Id == id && n.UserId == userId);

            if (notification == null) return RedirectToAction(nameof(Index));

            notification.IsRead = true;
            await _context.SaveChangesAsync();

            if (!string.IsNullOrWhiteSpace(notification.Url))
            {
                return Redirect(notification.Url);
            }

            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> MarkAllAsRead()
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrEmpty(userId)) return RedirectToAction("Login", "Account");

            var unread = await _context.Notifications
                .Where(n => n.UserId == userId && !n.IsRead)
                .ToListAsync();

            foreach (var item in unread)
            {
                item.IsRead = true;
            }

            await _context.SaveChangesAsync();
            TempData["Success"] = "Đã đánh dấu tất cả thông báo là đã đọc.";
            return RedirectToAction(nameof(Index));
        }
    }
}
