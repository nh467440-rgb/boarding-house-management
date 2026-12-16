using BaiCuoiKy.Models;
using BaiCuoiKy.Models.ViewModel;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace BaiCuoiKy.Controllers
{
    [Authorize]
    public class KhachLichSuController : Controller
    {
        private readonly AppDbContext _context;

        public KhachLichSuController(AppDbContext context)
        {
            _context = context;
        }

        private void SetLayout(string name = "Khách thuê")
        {
            ViewBag.UserName = name;
            ViewBag.UserRole = "Khách thuê";
            ViewBag.UserInitials = "KT";
            ViewBag.ActiveSection = "khach-lichsu";
        }

        public async Task<IActionResult> Index(string tab = "phong", int? troId = null, int? thang = null, int? nam = null, string? tuKhoa = null)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrWhiteSpace(userId))
            {
                return RedirectToAction("Login", "Account");
            }

            if (User.IsInRole("Admin"))
            {
                return RedirectToAction("Index", "AdminLichSu", new { tab, troId, thang, nam, tuKhoa });
            }

            var userEmail = User.FindFirstValue(ClaimTypes.Email) ?? User.Identity?.Name ?? string.Empty;

            var khach = await _context.KhachThues
                .AsNoTracking()
                .FirstOrDefaultAsync(k => k.UserId == userId || (!string.IsNullOrWhiteSpace(userEmail) && k.Email == userEmail));

            if (khach == null)
            {
                TempData["Error"] = "Tài khoản này chưa được liên kết với hồ sơ khách thuê.";
                return RedirectToAction("Dashboard", "Khachthue");
            }

            var tenKhach = khach.HoTen ?? User.Identity?.Name ?? "Khách thuê";
            SetLayout(tenKhach);

            tab = string.IsNullOrWhiteSpace(tab) ? "phong" : tab.ToLower();
            var namLoc = nam ?? DateTime.Now.Year;
            var tuKhoaLower = (tuKhoa ?? string.Empty).Trim().ToLower();

            var danhSachPhong = await _context.HopDongs
                .Include(h => h.Tro)
                .Where(h => h.UserId == userId || h.KhachThueId == khach.Id)
                .Where(h => h.Tro != null)
                .Select(h => new
                {
                    Id = h.TroId,
                    MaPhong = h.Tro!.MaPhong,
                    TieuDe = h.Tro.TieuDe
                })
                .Distinct()
                .OrderBy(x => x.MaPhong)
                .ToListAsync();

            if (!danhSachPhong.Any() && khach.TroId.HasValue)
            {
                danhSachPhong = await _context.Tros
                    .Where(t => t.Id == khach.TroId.Value)
                    .Select(t => new
                    {
                        Id = t.Id,
                        MaPhong = t.MaPhong,
                        TieuDe = t.TieuDe
                    })
                    .ToListAsync();
            }

            ViewBag.DanhSachPhong = danhSachPhong;

            var lichSuPhongQuery = _context.HopDongs
                .Include(h => h.Tro)
                .Include(h => h.KhachThue)
                .Where(h => h.UserId == userId || h.KhachThueId == khach.Id)
                .AsNoTracking();

            if (troId.HasValue)
            {
                lichSuPhongQuery = lichSuPhongQuery.Where(h => h.TroId == troId.Value);
            }

            if (thang.HasValue)
            {
                lichSuPhongQuery = lichSuPhongQuery.Where(h => h.NgayBatDau.Month == thang.Value || (h.NgayKetThuc.HasValue && h.NgayKetThuc.Value.Month == thang.Value));
            }

            if (nam.HasValue)
            {
                lichSuPhongQuery = lichSuPhongQuery.Where(h => h.NgayBatDau.Year == namLoc || (h.NgayKetThuc.HasValue && h.NgayKetThuc.Value.Year == namLoc));
            }

            var lichSuPhong = await lichSuPhongQuery
                .OrderByDescending(h => h.NgayBatDau)
                .Select(h => new LichSuPhongItem
                {
                    HopDongId = h.Id,
                    TroId = h.TroId,
                    SoHopDong = h.SoHopDong,
                    MaPhong = h.Tro != null ? h.Tro.MaPhong : "",
                    TenPhong = h.Tro != null ? h.Tro.TieuDe : "",
                    KhachThue = h.KhachThue != null ? h.KhachThue.HoTen : tenKhach,
                    SoDienThoai = h.KhachThue != null ? h.KhachThue.SoDienThoai : "",
                    NgayBatDau = h.NgayBatDau,
                    NgayKetThuc = h.NgayKetThuc,
                    TrangThai = h.TrangThai,
                    GiaThue = h.GiaThueHangThang,
                    TienCoc = h.TienCoc,
                    GhiChu = h.GhiChu ?? ""
                })
                .ToListAsync();

            if (!string.IsNullOrWhiteSpace(tuKhoaLower))
            {
                lichSuPhong = lichSuPhong
                    .Where(x =>
                        (x.MaPhong ?? string.Empty).ToLower().Contains(tuKhoaLower) ||
                        (x.TenPhong ?? string.Empty).ToLower().Contains(tuKhoaLower) ||
                        (x.KhachThue ?? string.Empty).ToLower().Contains(tuKhoaLower) ||
                        (x.SoHopDong ?? string.Empty).ToLower().Contains(tuKhoaLower) ||
                        (x.GhiChu ?? string.Empty).ToLower().Contains(tuKhoaLower))
                    .ToList();
            }

            var lichSuThanhToanQuery = _context.LichSuThanhToans
                .Include(l => l.HoaDon).ThenInclude(h => h!.Tro)
                .Include(l => l.YeuCauSuaChua).ThenInclude(y => y!.Tro)
                .Include(l => l.NguoiXacNhan)
                .Where(l =>
                    (l.HoaDon != null && (l.HoaDon.UserId == userId || l.HoaDon.UserId == khach.UserId)) ||
                    (l.YeuCauSuaChua != null && (l.YeuCauSuaChua.UserId == userId || l.YeuCauSuaChua.UserId == khach.UserId)))
                .AsNoTracking();

            if (troId.HasValue)
            {
                lichSuThanhToanQuery = lichSuThanhToanQuery.Where(l =>
                    (l.HoaDon != null && l.HoaDon.TroId == troId.Value) ||
                    (l.YeuCauSuaChua != null && l.YeuCauSuaChua.TroId == troId.Value));
            }

            if (thang.HasValue)
            {
                lichSuThanhToanQuery = lichSuThanhToanQuery.Where(l => l.NgayThanhToan.Month == thang.Value);
            }

            if (nam.HasValue)
            {
                lichSuThanhToanQuery = lichSuThanhToanQuery.Where(l => l.NgayThanhToan.Year == namLoc);
            }

            var lichSuThanhToan = await lichSuThanhToanQuery
                .OrderByDescending(l => l.NgayThanhToan)
                .Select(l => new LichSuThanhToanItem
                {
                    LichSuId = l.Id,
                    HoaDonId = l.HoaDonId,
                    YeuCauSuaChuaId = l.YeuCauSuaChuaId,
                    TroId = l.HoaDon != null ? l.HoaDon.TroId : (l.YeuCauSuaChua != null ? l.YeuCauSuaChua.TroId : 0),
                    LoaiGiaoDich = l.LoaiGiaoDich,
                    LoaiHienThi = l.LoaiGiaoDich == "SuaChua" ? "Sửa chữa" : "Hóa đơn",
                    MaGiaoDich = l.MaGiaoDich ?? ("GD" + l.Id),
                    MaPhong = l.HoaDon != null && l.HoaDon.Tro != null ? l.HoaDon.Tro.MaPhong : (l.YeuCauSuaChua != null && l.YeuCauSuaChua.Tro != null ? l.YeuCauSuaChua.Tro.MaPhong : ""),
                    KhachThue = tenKhach,
                    Thang = l.HoaDon != null ? l.HoaDon.Thang : l.NgayThanhToan.Month,
                    Nam = l.HoaDon != null ? l.HoaDon.Nam : l.NgayThanhToan.Year,
                    SoTien = l.SoTien,
                    NgayThanhToan = l.NgayThanhToan,
                    PhuongThuc = l.PhuongThuc,
                    NguoiXacNhan = l.NguoiXacNhan != null ? (l.NguoiXacNhan.FullName ?? l.NguoiXacNhan.UserName ?? "Admin") : "Admin",
                    GhiChu = l.GhiChu,
                    NoiDungChuyenKhoan = l.NoiDungChuyenKhoan ?? ""
                })
                .ToListAsync();

            if (!string.IsNullOrWhiteSpace(tuKhoaLower))
            {
                lichSuThanhToan = lichSuThanhToan
                    .Where(x =>
                        (x.MaGiaoDich ?? string.Empty).ToLower().Contains(tuKhoaLower) ||
                        (x.MaPhong ?? string.Empty).ToLower().Contains(tuKhoaLower) ||
                        (x.LoaiHienThi ?? string.Empty).ToLower().Contains(tuKhoaLower) ||
                        (x.NoiDungChuyenKhoan ?? string.Empty).ToLower().Contains(tuKhoaLower) ||
                        (x.GhiChu ?? string.Empty).ToLower().Contains(tuKhoaLower))
                    .ToList();
            }

            return View(new LichSuTongHopViewModel
            {
                Tab = tab == "thanhtoan" ? "thanhtoan" : "phong",
                TroId = troId,
                Thang = thang,
                Nam = namLoc,
                TuKhoa = tuKhoa,
                LichSuPhong = lichSuPhong,
                LichSuThanhToan = lichSuThanhToan
            });
        }
    }
}
