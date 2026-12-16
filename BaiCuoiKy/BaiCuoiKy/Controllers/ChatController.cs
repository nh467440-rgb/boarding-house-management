using BaiCuoiKy.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace BaiCuoiKy.Controllers
{
    [Authorize]
    public class ChatController : Controller
    {
        private readonly AppDbContext _context;

        public ChatController(AppDbContext context)
        {
            _context = context;
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Send(string noiDung)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrEmpty(userId))
            {
                return RedirectToAction("Login", "Account");
            }

            if (string.IsNullOrWhiteSpace(noiDung))
            {
                TempData["ChatError"] = "Vui lòng nhập nội dung tin nhắn.";
                return RedirectBack();
            }

            var khachThue = await _context.KhachThues
                .AsNoTracking()
                .FirstOrDefaultAsync(k => k.UserId == userId && k.TrangThai == "DangThue");

            var message = new ChatMessage
            {
                UserId = userId,
                KhachThueId = khachThue?.Id,
                TroId = khachThue?.TroId,
                NoiDung = noiDung.Trim(),
                NguoiGui = User.IsInRole("Admin") ? "Admin" : "KhachThue",
                DaDoc = User.IsInRole("Admin"),
                NgayGui = DateTime.Now
            };

            _context.ChatMessages.Add(message);
            await _context.SaveChangesAsync();

            TempData["ChatSuccess"] = "Tin nhắn đã được gửi cho quản trị viên.";
            return RedirectBack();
        }

        private IActionResult RedirectBack()
        {
            var referer = Request.Headers["Referer"].ToString();
            if (!string.IsNullOrWhiteSpace(referer))
            {
                return Redirect(referer);
            }

            if (User.IsInRole("Khachthue"))
            {
                return RedirectToAction("Dashboard", "Khachthue");
            }

            return RedirectToAction("Index", "Home");
        }

    }
}
