using BaiCuoiKy.Models;
using BaiCuoiKy.Models.ViewModel;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace BaiCuoiKy.Controllers
{
    [Authorize(Roles = "Admin")]
    public class AdminSuaChuaController : Controller
    {
        private readonly AppDbContext _context;

        public AdminSuaChuaController(AppDbContext context)
        {
            _context = context;
        }

        private async Task LoadPhongDangThueAsync(int? selectedTroId = null)
        {
            var phongDangThue = await _context.KhachThues
                .Include(k => k.Tro)
                .Where(k => k.TrangThai == "DangThue" && k.TroId != null)
                .OrderBy(k => k.Tro!.MaPhong)
                .Select(k => new
                {
                    TroId = k.TroId!.Value,
                    TenPhong = k.Tro!.MaPhong + " - " + k.Tro.TieuDe + " (" + k.HoTen + ")"
                })
                .ToListAsync();

            ViewBag.PhongDangThue = new SelectList(phongDangThue, "TroId", "TenPhong", selectedTroId);
        }

        private string HienThiTrangThai(string trangThai)
        {
            return trangThai switch
            {
                "Moi" => "Mới gửi",
                "DaTiepNhan" => "Đã tiếp nhận",
                "ChoKhachThanhToan" => "Chờ khách thanh toán",
                "ChoXacNhanThanhToan" => "Chờ xác nhận thanh toán",
                "DaThanhToan" => "Đã thanh toán",
                "HoanThanh" => "Hoàn thành",
                "Huy" => "Đã hủy",
                _ => "Không xác định"
            };
        }

        [HttpGet]
        public async Task<IActionResult> Index(string? trangThai = null, string? searchKeyword = null)
        {
            ViewBag.ActiveSection = "repair";
            ViewBag.TrangThai = trangThai;
            ViewBag.SearchKeyword = searchKeyword;
            ViewBag.HienThiTrangThai = new Func<string, string>(HienThiTrangThai);

            await LoadPhongDangThueAsync();

            var query = _context.YeuCauSuaChuas
                .Include(y => y.Tro)
                .Include(y => y.KhachThue)
                .Include(y => y.User)
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(trangThai) && trangThai != "All")
            {
                query = query.Where(y => y.TrangThai == trangThai);
            }

            if (!string.IsNullOrWhiteSpace(searchKeyword))
            {
                var keyword = searchKeyword.ToLower();
                query = query.Where(y =>
                    y.TieuDe.ToLower().Contains(keyword) ||
                    y.NoiDung.ToLower().Contains(keyword) ||
                    (y.Tro != null && (y.Tro.MaPhong.ToLower().Contains(keyword) || y.Tro.TieuDe.ToLower().Contains(keyword))) ||
                    (y.KhachThue != null && y.KhachThue.HoTen.ToLower().Contains(keyword)));
            }

            var yeuCau = await query
                .OrderByDescending(y => y.TrangThai == "Moi")
                .ThenByDescending(y => y.TrangThai == "ChoXacNhanThanhToan")
                .ThenByDescending(y => y.NgayGui)
                .ToListAsync();

            return View(yeuCau);
        }

        [HttpGet]
        public async Task<IActionResult> Create()
        {
            ViewBag.ActiveSection = "repair";
            await LoadPhongDangThueAsync();
            return View(new CreateYeuCauSuaChuaViewModel());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(CreateYeuCauSuaChuaViewModel model)
        {
            ViewBag.ActiveSection = "repair";
            await LoadPhongDangThueAsync(model.TroId);

            if (!ModelState.IsValid)
            {
                return View(model);
            }

            var khachThue = await _context.KhachThues
                .Include(k => k.User)
                .FirstOrDefaultAsync(k => k.TroId == model.TroId && k.TrangThai == "DangThue");

            if (khachThue == null || string.IsNullOrWhiteSpace(khachThue.UserId))
            {
                ModelState.AddModelError(nameof(model.TroId), "Phòng này chưa có khách đang thuê nên không thể tạo yêu cầu sửa chữa.");
                return View(model);
            }

            var yeuCau = new YeuCauSuaChua
            {
                TroId = model.TroId,
                KhachThueId = khachThue.Id,
                UserId = khachThue.UserId,
                TieuDe = model.TieuDe.Trim(),
                NoiDung = model.NoiDung.Trim(),
                GhiChuAdmin = model.GhiChuAdmin,
                TrangThai = "DaTiepNhan",
                NgayGui = DateTime.Now,
                NgayTiepNhan = DateTime.Now
            };

            _context.YeuCauSuaChuas.Add(yeuCau);
            await _context.SaveChangesAsync();

            TempData["Success"] = "Đã thêm yêu cầu sửa chữa cho phòng đang thuê.";
            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> TiepNhan(int id)
        {
            var yeuCau = await _context.YeuCauSuaChuas.FindAsync(id);
            if (yeuCau == null) return NotFound();

            yeuCau.TrangThai = "DaTiepNhan";
            yeuCau.NgayTiepNhan = DateTime.Now;
            await _context.SaveChangesAsync();

            TempData["Success"] = "Đã tiếp nhận yêu cầu sửa chữa.";
            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> BaoGia(BaoGiaSuaChuaViewModel model)
        {
            var yeuCau = await _context.YeuCauSuaChuas.FindAsync(model.Id);
            if (yeuCau == null) return NotFound();

            if (!ModelState.IsValid)
            {
                TempData["Error"] = "Chi phí báo giá không hợp lệ.";
                return RedirectToAction(nameof(Index));
            }

            yeuCau.ChiPhiSuaChua = model.ChiPhiSuaChua;
            yeuCau.CanKhachThanhToan = model.CanKhachThanhToan && model.ChiPhiSuaChua > 0;
            yeuCau.GhiChuAdmin = model.GhiChuAdmin;
            yeuCau.NgayBaoGia = DateTime.Now;

            if (yeuCau.CanKhachThanhToan)
            {
                yeuCau.TrangThai = "ChoKhachThanhToan";
                yeuCau.NgayKhachGuiXacNhan = null;
                yeuCau.NgayXacNhanThanhToan = null;
            }
            else
            {
                yeuCau.TrangThai = "DaTiepNhan";
            }

            await _context.SaveChangesAsync();

            TempData["Success"] = yeuCau.CanKhachThanhToan
                ? "Đã báo giá và gửi yêu cầu thanh toán cho khách thuê."
                : "Đã lưu báo giá sửa chữa. Yêu cầu này không bắt khách thanh toán.";

            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> XacNhanDaThanhToan(int id)
        {
            var yeuCau = await _context.YeuCauSuaChuas
                .Include(y => y.Tro)
                .Include(y => y.KhachThue)
                .Include(y => y.User)
                .FirstOrDefaultAsync(y => y.Id == id);

            if (yeuCau == null) return NotFound();

            yeuCau.TrangThai = "DaThanhToan";
            yeuCau.NgayXacNhanThanhToan = DateTime.Now;

            var adminId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            var noiDungChuyenKhoan = $"SC{yeuCau.Id} P{yeuCau.Tro?.MaPhong ?? yeuCau.TroId.ToString()}".Trim();

            var daCoLichSu = await _context.LichSuThanhToans
                .AnyAsync(l => l.LoaiGiaoDich == "SuaChua" && l.YeuCauSuaChuaId == yeuCau.Id);

            if (!daCoLichSu && yeuCau.ChiPhiSuaChua > 0)
            {
                _context.LichSuThanhToans.Add(new LichSuThanhToan
                {
                    YeuCauSuaChuaId = yeuCau.Id,
                    LoaiGiaoDich = "SuaChua",
                    MaGiaoDich = $"GD{DateTime.Now:yyyyMMddHHmmss}-SC{yeuCau.Id}",
                    NoiDungChuyenKhoan = noiDungChuyenKhoan,
                    NgayThanhToan = yeuCau.NgayXacNhanThanhToan.Value,
                    SoTien = yeuCau.ChiPhiSuaChua,
                    PhuongThuc = "ChuyenKhoan",
                    NguoiXacNhanId = adminId,
                    GhiChu = $"Admin xác nhận thanh toán chi phí sửa chữa #{yeuCau.Id} phòng {yeuCau.Tro?.MaPhong ?? yeuCau.TroId.ToString()}."
                });
            }

            if (!string.IsNullOrWhiteSpace(yeuCau.UserId))
            {
                _context.Notifications.Add(new Notification
                {
                    UserId = yeuCau.UserId,
                    CreatedAt = DateTime.Now,
                    IsRead = false,
                    Message = $"Chi phí sửa chữa yêu cầu #{yeuCau.Id} đã được xác nhận thanh toán.",
                    Url = "/Khachthue/YeuCauSuaChua"
                });
            }

            await _context.SaveChangesAsync();

            TempData["Success"] = "Đã xác nhận khách thanh toán chi phí sửa chữa và lưu vào lịch sử thanh toán.";
            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> HoanThanh(int id)
        {
            var yeuCau = await _context.YeuCauSuaChuas.FindAsync(id);
            if (yeuCau == null) return NotFound();

            yeuCau.TrangThai = "HoanThanh";
            yeuCau.NgayHoanThanh = DateTime.Now;
            await _context.SaveChangesAsync();

            TempData["Success"] = "Đã đánh dấu hoàn thành yêu cầu sửa chữa.";
            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Huy(int id)
        {
            var yeuCau = await _context.YeuCauSuaChuas.FindAsync(id);
            if (yeuCau == null) return NotFound();

            yeuCau.TrangThai = "Huy";
            await _context.SaveChangesAsync();

            TempData["Success"] = "Đã hủy yêu cầu sửa chữa.";
            return RedirectToAction(nameof(Index));
        }
    }
}
