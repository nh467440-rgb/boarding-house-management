using BaiCuoiKy.Models;
using BaiCuoiKy.Models.ViewModel;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BaiCuoiKy.Controllers
{
    [Authorize(Roles = "Admin")]
    public class AdminChatController : Controller
    {
        private readonly AppDbContext _context;

        public AdminChatController(AppDbContext context)
        {
            _context = context;
        }

        public async Task<IActionResult> Index()
        {
            ViewBag.Title = "Tin nhắn hỗ trợ";
            ViewBag.ActiveSection = "chat";

            var messages = await _context.ChatMessages
                .Include(m => m.User)
                .Include(m => m.Tro)
                .Include(m => m.KhachThue)
                .OrderByDescending(m => m.NgayGui)
                .ToListAsync();

            var model = messages
                .GroupBy(m => m.UserId)
                .Select(g =>
                {
                    var last = g.OrderByDescending(x => x.NgayGui).First();
                    var khach = g.Select(x => x.KhachThue).FirstOrDefault(x => x != null);
                    var user = g.Select(x => x.User).FirstOrDefault(x => x != null);
                    var tro = g.Select(x => x.Tro).FirstOrDefault(x => x != null);

                    return new AdminChatThreadViewModel
                    {
                        UserId = g.Key,
                        TenKhach = khach?.HoTen ?? user?.FullName ?? user?.UserName ?? "Khách thuê",
                        Email = khach?.Email ?? user?.Email,
                        MaPhong = tro?.MaPhong ?? tro?.TieuDe,
                        TinNhanCuoi = last.NoiDung,
                        NgayGuiCuoi = last.NgayGui,
                        SoTinChuaDoc = g.Count(x => x.NguoiGui == "KhachThue" && !x.DaDoc)
                    };
                })
                .OrderByDescending(x => x.SoTinChuaDoc)
                .ThenByDescending(x => x.NgayGuiCuoi)
                .ToList();

            return View(model);
        }

        public async Task<IActionResult> Details(string userId)
        {
            if (string.IsNullOrWhiteSpace(userId))
            {
                return RedirectToAction(nameof(Index));
            }

            ViewBag.Title = "Chi tiết chat";
            ViewBag.ActiveSection = "chat";

            var messages = await _context.ChatMessages
                .Include(m => m.User)
                .Include(m => m.Tro)
                .Include(m => m.KhachThue)
                .Where(m => m.UserId == userId)
                .OrderBy(m => m.NgayGui)
                .ToListAsync();

            if (!messages.Any())
            {
                TempData["Error"] = "Không tìm thấy cuộc trò chuyện.";
                return RedirectToAction(nameof(Index));
            }

            var unread = messages.Where(m => m.NguoiGui == "KhachThue" && !m.DaDoc).ToList();
            if (unread.Any())
            {
                foreach (var item in unread)
                {
                    item.DaDoc = true;
                }
                await _context.SaveChangesAsync();
            }

            var khach = messages.Select(m => m.KhachThue).FirstOrDefault(k => k != null);
            var user = messages.Select(m => m.User).FirstOrDefault(u => u != null);
            var tro = messages.Select(m => m.Tro).FirstOrDefault(t => t != null);

            var model = new AdminChatDetailViewModel
            {
                UserId = userId,
                TenKhach = khach?.HoTen ?? user?.FullName ?? user?.UserName ?? "Khách thuê",
                Email = khach?.Email ?? user?.Email,
                MaPhong = tro?.MaPhong ?? tro?.TieuDe,
                TinNhans = messages
            };

            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Reply(string userId, string noiDung)
        {
            if (string.IsNullOrWhiteSpace(userId))
            {
                return RedirectToAction(nameof(Index));
            }

            if (string.IsNullOrWhiteSpace(noiDung))
            {
                TempData["Error"] = "Vui lòng nhập nội dung phản hồi.";
                return RedirectToAction(nameof(Details), new { userId });
            }

            var khachThue = await _context.KhachThues
                .AsNoTracking()
                .FirstOrDefaultAsync(k => k.UserId == userId);

            _context.ChatMessages.Add(new ChatMessage
            {
                UserId = userId,
                KhachThueId = khachThue?.Id,
                TroId = khachThue?.TroId,
                NoiDung = noiDung.Trim(),
                NguoiGui = "Admin",
                DaDoc = true,
                NgayGui = DateTime.Now
            });

            await _context.SaveChangesAsync();
            TempData["Success"] = "Đã gửi phản hồi cho khách thuê.";

            return RedirectToAction(nameof(Details), new { userId });
        }
    }
}
