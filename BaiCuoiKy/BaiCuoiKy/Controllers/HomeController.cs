using BaiCuoiKy.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using System.Diagnostics;
using System.Net;
using System.Net.Mail;
using System.Security.Claims;

namespace BaiCuoiKy.Controllers
{
    public class HomeController : Controller
    {
        private readonly ILogger<HomeController> _logger;
        private readonly AppDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;

        public HomeController(ILogger<HomeController> logger, AppDbContext context, UserManager<ApplicationUser> userManager)
        {
            _logger = logger;
            _context = context;
            _userManager = userManager; 
        }


        // ==================== TRANG CHỦ ====================
        public async Task<IActionResult> Index()
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);

            // 🔔 Notifications
            if (userId != null)
            {
                ViewBag.Notifications = await _context.Notifications
                    .Where(n => n.UserId == userId)
                    .OrderByDescending(n => n.CreatedAt)
                    .Take(5)
                    .ToListAsync();

                ViewBag.NotiCount = await _context.Notifications
                    .CountAsync(n => n.UserId == userId && !n.IsRead);
            }

            // 📂 Load danh mục cho dropdown
            ViewBag.Categories = await _context.Categories
                .Where(c => c.TrangThai == true)
                .ToListAsync();

       

            try
            {
                var danhSachTro = await _context.Tros
                    .Include(t => t.AnhPhongs)
                    .Where(t => (t.TrangThai == TrangThaiPhong.DangTrong
                             || t.TrangThai == TrangThaiPhong.DangXuLy)
                             && !t.IsDeleted) // Lọc thêm điều kiện chưa bị xóa
                    .OrderByDescending(t => t.NgayDang)
                    .Take(8)
                    .ToListAsync();

                return View(danhSachTro);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to load home index data");
                return View(new List<Tro>());
            }
        }

        // ==================== TÌM KIẾM ====================
        // ==================== CHI TIẾT ====================
        public async Task<IActionResult> Details(int? id)
        {
            if (id == null) return NotFound();

            // Thêm đoạn này để Navbar có dữ liệu hiển thị
            ViewBag.Categories = await _context.Categories
                .Where(c => c.TrangThai == true)
                .ToListAsync();

            var tro = await _context.Tros
                .Include(t => t.User)
                .Include(t => t.AnhPhongs)
                .Include(t => t.Reviews)
                .ThenInclude(r => r.User)
                .FirstOrDefaultAsync(m => m.Id == id.Value);

            if (tro == null) return NotFound();

            return View("~/Views/Tro/Details.cshtml", tro);
        }


        // ==================== DANH MỤC PHÒNG NGOÀI TRANG CHỦ ====================
        [HttpGet]
        public async Task<IActionResult> Category(int? categoryId)
        {
            var categories = await _context.Categories
                .Where(c => c.TrangThai == true)
                .OrderBy(c => c.TenDanhMuc)
                .ToListAsync();

            var selectedCategoryId = categoryId ?? categories.FirstOrDefault()?.Id;

            var roomsQuery = _context.Tros
                .Include(t => t.Category)
                .Include(t => t.AnhPhongs)
                .Where(t => !t.IsDeleted &&
                            (t.TrangThai == TrangThaiPhong.DangTrong ||
                             t.TrangThai == TrangThaiPhong.DangXuLy));

            if (selectedCategoryId.HasValue)
            {
                roomsQuery = roomsQuery.Where(t => t.CategoryId == selectedCategoryId.Value);
            }

            var rooms = await roomsQuery
                .OrderByDescending(t => t.NgayDang)
                .ToListAsync();

            ViewBag.Categories = categories;
            ViewBag.SelectedCategoryId = selectedCategoryId;
            ViewBag.SelectedCategory = categories.FirstOrDefault(c => c.Id == selectedCategoryId);

            await LoadHomeNavbarDataAsync();
            return View(rooms);
        }

        // ==================== TÌM KIẾM PHÒNG ====================
        [HttpGet]
        public async Task<IActionResult> Search(string? tukhoa, int? categoryId, string? gia, string? khuvuc)
        {
            var categories = await _context.Categories
                .Where(c => c.TrangThai == true)
                .OrderBy(c => c.TenDanhMuc)
                .ToListAsync();

            var roomsQuery = _context.Tros
                .Include(t => t.Category)
                .Include(t => t.AnhPhongs)
                .Where(t => !t.IsDeleted &&
                            (t.TrangThai == TrangThaiPhong.DangTrong ||
                             t.TrangThai == TrangThaiPhong.DangXuLy));

            if (!string.IsNullOrWhiteSpace(tukhoa))
            {
                var keyword = tukhoa.Trim();
                roomsQuery = roomsQuery.Where(t =>
                    t.TieuDe.Contains(keyword) ||
                    t.MaPhong.Contains(keyword) ||
                    t.MoTa.Contains(keyword) ||
                    (t.Category != null && t.Category.TenDanhMuc.Contains(keyword)));
            }

            if (categoryId.HasValue)
            {
                roomsQuery = roomsQuery.Where(t => t.CategoryId == categoryId.Value);
            }

            if (!string.IsNullOrWhiteSpace(gia))
            {
                var parts = gia.Split('-', StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length == 2)
                {
                    if (decimal.TryParse(parts[0], out var minPrice))
                    {
                        roomsQuery = roomsQuery.Where(t => t.Gia >= minPrice);
                    }

                    if (!string.Equals(parts[1], "max", StringComparison.OrdinalIgnoreCase) &&
                        decimal.TryParse(parts[1], out var maxPrice))
                    {
                        roomsQuery = roomsQuery.Where(t => t.Gia <= maxPrice);
                    }
                }
            }

            // Bài hiện tại đã bỏ cột địa chỉ/khu vực của phòng, nên khu vực được hiểu là từ khóa phụ trong mô tả/tên phòng.
            if (!string.IsNullOrWhiteSpace(khuvuc))
            {
                var area = khuvuc.Trim();
                roomsQuery = roomsQuery.Where(t => t.TieuDe.Contains(area) || t.MoTa.Contains(area));
            }

            var rooms = await roomsQuery
                .OrderByDescending(t => t.NgayDang)
                .ToListAsync();

            ViewBag.Categories = categories;
            ViewBag.CategoryIdDaChon = categoryId;
            ViewBag.GiaDaChon = gia;
            ViewBag.TuKhoa = tukhoa;
            ViewBag.KhuVucDaChon = khuvuc;
            ViewBag.KhuVucs = new List<string>();

            await LoadHomeNavbarDataAsync();
            return View(rooms);
        }

        // ==================== ERROR ====================
        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Error()
        {
            return View(new ErrorViewModel
            {
                RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier
            });
        }



        // ==================== ĐÁNH GIÁ (REVIEW) ====================
        [HttpPost]
        [Authorize]
        public async Task<IActionResult> PostReview(int TroId, int Rating, string Comment)
        {
            // 1. Lấy ID của người dùng đang đăng nhập
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);

            // 2. Kiểm tra dữ liệu đầu vào
            if (string.IsNullOrWhiteSpace(Comment))
            {
                // Có thể dùng TempData để thông báo lỗi nếu cần
                return RedirectToAction("Details", new { id = TroId });
            }

            // 3. Tạo một đánh giá mới
            var review = new Review
            {
                TroId = TroId,
                UserId = userId,
                Rating = Rating,
                Comment = Comment,
                NgayDanhGia = DateTime.Now,
                IsHidden = false
            };

            // 4. Lưu vào Database
            _context.Add(review);
            await _context.SaveChangesAsync();

            // 5. Load lại trang Chi tiết phòng để hiển thị đánh giá mới
            return RedirectToAction("Details", new { id = TroId });
        }
        // ==================== CHÍNH SÁCH BẢO MẬT ====================
        public IActionResult Privacy()
        {
            return View();
        }

        private async Task LoadHomeNavbarDataAsync()
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);

            if (!string.IsNullOrEmpty(userId))
            {
                ViewBag.Notifications = await _context.Notifications
                    .Where(n => n.UserId == userId)
                    .OrderByDescending(n => n.CreatedAt)
                    .Take(5)
                    .ToListAsync();

                ViewBag.NotiCount = await _context.Notifications
                    .CountAsync(n => n.UserId == userId && !n.IsRead);
            }

            if (ViewBag.Categories == null)
            {
                ViewBag.Categories = await _context.Categories
                    .Where(c => c.TrangThai == true)
                    .OrderBy(c => c.TenDanhMuc)
                    .ToListAsync();
            }
        }
    }
}