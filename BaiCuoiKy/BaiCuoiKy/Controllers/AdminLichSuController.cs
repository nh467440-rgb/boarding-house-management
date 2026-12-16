using BaiCuoiKy.Models;
using BaiCuoiKy.Models.ViewModel;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BaiCuoiKy.Controllers
{
    [Authorize(Roles = "Admin")]
    public class AdminLichSuController : Controller
    {
        private readonly AppDbContext _context;

        public AdminLichSuController(AppDbContext context)
        {
            _context = context;
        }

        public async Task<IActionResult> Index(string tab = "phong", int? troId = null, int? thang = null, int? nam = null, string? tuKhoa = null)
        {
            ViewBag.ActiveSection = "lichsu";
            tab = string.IsNullOrWhiteSpace(tab) ? "phong" : tab.ToLower();
            nam ??= DateTime.Now.Year;

            ViewBag.DanhSachPhong = await _context.Tros
                .Where(t => !t.IsDeleted)
                .OrderBy(t => t.MaPhong)
                .Select(t => new { t.Id, t.MaPhong, t.TieuDe })
                .ToListAsync();

            var lichSuPhongQuery = _context.HopDongs
                .Include(h => h.Tro)
                .Include(h => h.KhachThue)
                .Include(h => h.User)
                .AsNoTracking()
                .AsQueryable();

            if (troId.HasValue && troId.Value > 0)
                lichSuPhongQuery = lichSuPhongQuery.Where(h => h.TroId == troId.Value);

            if (nam.HasValue && nam.Value > 0)
                lichSuPhongQuery = lichSuPhongQuery.Where(h => h.NgayBatDau.Year == nam.Value || (h.NgayKetThuc.HasValue && h.NgayKetThuc.Value.Year == nam.Value));

            if (thang.HasValue && thang.Value > 0)
                lichSuPhongQuery = lichSuPhongQuery.Where(h =>
                    (h.NgayBatDau.Month == thang.Value && (!nam.HasValue || h.NgayBatDau.Year == nam.Value)) ||
                    (h.NgayKetThuc.HasValue && h.NgayKetThuc.Value.Month == thang.Value && (!nam.HasValue || h.NgayKetThuc.Value.Year == nam.Value)));

            if (!string.IsNullOrWhiteSpace(tuKhoa))
            {
                var keyword = tuKhoa.Trim().ToLower();
                lichSuPhongQuery = lichSuPhongQuery.Where(h =>
                    (h.Tro != null && ((h.Tro.MaPhong != null && h.Tro.MaPhong.ToLower().Contains(keyword)) || (h.Tro.TieuDe != null && h.Tro.TieuDe.ToLower().Contains(keyword)))) ||
                    (h.KhachThue != null && h.KhachThue.HoTen.ToLower().Contains(keyword)) ||
                    (h.User != null && ((h.User.FullName != null && h.User.FullName.ToLower().Contains(keyword)) || (h.User.UserName != null && h.User.UserName.ToLower().Contains(keyword)))));
            }

            var lichSuPhong = await lichSuPhongQuery
                .OrderBy(h => h.Tro != null ? h.Tro.MaPhong : string.Empty)
                .ThenByDescending(h => h.NgayKetThuc ?? h.NgayBatDau)
                .Select(h => new LichSuPhongItem
                {
                    HopDongId = h.Id,
                    TroId = h.TroId,
                    SoHopDong = h.SoHopDong,
                    MaPhong = h.Tro != null ? h.Tro.MaPhong : "",
                    TenPhong = h.Tro != null ? h.Tro.TieuDe : "",
                    KhachThue = h.KhachThue != null ? h.KhachThue.HoTen : (h.User != null ? (h.User.FullName ?? h.User.UserName ?? "Khách thuê") : "Khách thuê"),
                    SoDienThoai = h.KhachThue != null ? h.KhachThue.SoDienThoai : "",
                    NgayBatDau = h.NgayBatDau,
                    NgayKetThuc = h.NgayKetThuc,
                    TrangThai = h.TrangThai,
                    GiaThue = h.GiaThueHangThang,
                    TienCoc = h.TienCoc,
                    GhiChu = h.GhiChu ?? ""
                })
                .ToListAsync();

            var thanhToanQuery = _context.LichSuThanhToans
                .Include(l => l.HoaDon).ThenInclude(h => h!.Tro)
                .Include(l => l.HoaDon).ThenInclude(h => h!.User)
                .Include(l => l.YeuCauSuaChua).ThenInclude(y => y!.Tro)
                .Include(l => l.YeuCauSuaChua).ThenInclude(y => y!.User)
                .Include(l => l.YeuCauSuaChua).ThenInclude(y => y!.KhachThue)
                .Include(l => l.NguoiXacNhan)
                .AsNoTracking()
                .AsQueryable();

            if (troId.HasValue && troId.Value > 0)
                thanhToanQuery = thanhToanQuery.Where(l =>
                    (l.HoaDon != null && l.HoaDon.TroId == troId.Value) ||
                    (l.YeuCauSuaChua != null && l.YeuCauSuaChua.TroId == troId.Value));

            if (nam.HasValue && nam.Value > 0)
                thanhToanQuery = thanhToanQuery.Where(l => l.NgayThanhToan.Year == nam.Value);

            if (thang.HasValue && thang.Value > 0)
                thanhToanQuery = thanhToanQuery.Where(l => l.NgayThanhToan.Month == thang.Value);

            if (!string.IsNullOrWhiteSpace(tuKhoa))
            {
                var keyword = tuKhoa.Trim().ToLower();
                thanhToanQuery = thanhToanQuery.Where(l =>
                    (l.HoaDon != null && l.HoaDon.Tro != null && ((l.HoaDon.Tro.MaPhong != null && l.HoaDon.Tro.MaPhong.ToLower().Contains(keyword)) || (l.HoaDon.Tro.TieuDe != null && l.HoaDon.Tro.TieuDe.ToLower().Contains(keyword)))) ||
                    (l.HoaDon != null && l.HoaDon.User != null && ((l.HoaDon.User.FullName != null && l.HoaDon.User.FullName.ToLower().Contains(keyword)) || (l.HoaDon.User.UserName != null && l.HoaDon.User.UserName.ToLower().Contains(keyword)))) ||
                    (l.YeuCauSuaChua != null && l.YeuCauSuaChua.Tro != null && ((l.YeuCauSuaChua.Tro.MaPhong != null && l.YeuCauSuaChua.Tro.MaPhong.ToLower().Contains(keyword)) || (l.YeuCauSuaChua.Tro.TieuDe != null && l.YeuCauSuaChua.Tro.TieuDe.ToLower().Contains(keyword)))) ||
                    (l.YeuCauSuaChua != null && l.YeuCauSuaChua.KhachThue != null && l.YeuCauSuaChua.KhachThue.HoTen.ToLower().Contains(keyword)) ||
                    (l.GhiChu != null && l.GhiChu.ToLower().Contains(keyword)) ||
                    (l.MaGiaoDich != null && l.MaGiaoDich.ToLower().Contains(keyword)) ||
                    (l.NoiDungChuyenKhoan != null && l.NoiDungChuyenKhoan.ToLower().Contains(keyword)));
            }

            var caiDat = await _context.CaiDatThanhToans.AsNoTracking().FirstOrDefaultAsync(c => c.DangSuDung);

            var lichSuThanhToanRaw = await thanhToanQuery
                .OrderByDescending(l => l.NgayThanhToan)
                .Select(l => new
                {
                    l.Id,
                    l.HoaDonId,
                    l.YeuCauSuaChuaId,
                    l.LoaiGiaoDich,
                    l.MaGiaoDich,
                    l.NoiDungChuyenKhoan,
                    l.SoTien,
                    l.NgayThanhToan,
                    l.PhuongThuc,
                    l.GhiChu,
                    TroId = l.HoaDon != null ? l.HoaDon.TroId : (l.YeuCauSuaChua != null ? l.YeuCauSuaChua.TroId : 0),
                    MaPhong = l.HoaDon != null && l.HoaDon.Tro != null ? l.HoaDon.Tro.MaPhong : (l.YeuCauSuaChua != null && l.YeuCauSuaChua.Tro != null ? l.YeuCauSuaChua.Tro.MaPhong : ""),
                    KhachThue = l.HoaDon != null && l.HoaDon.User != null
                        ? (l.HoaDon.User.FullName ?? l.HoaDon.User.UserName ?? "Khách thuê")
                        : (l.YeuCauSuaChua != null && l.YeuCauSuaChua.KhachThue != null
                            ? l.YeuCauSuaChua.KhachThue.HoTen
                            : (l.YeuCauSuaChua != null && l.YeuCauSuaChua.User != null ? (l.YeuCauSuaChua.User.FullName ?? l.YeuCauSuaChua.User.UserName ?? "Khách thuê") : "Khách thuê")),
                    Thang = l.HoaDon != null ? l.HoaDon.Thang : l.NgayThanhToan.Month,
                    Nam = l.HoaDon != null ? l.HoaDon.Nam : l.NgayThanhToan.Year,
                    NgayLapHoaDon = l.HoaDon != null ? l.HoaDon.NgayLap : (l.YeuCauSuaChua != null ? l.YeuCauSuaChua.NgayGui : DateTime.MinValue),
                    NguoiXacNhan = l.NguoiXacNhan != null ? (l.NguoiXacNhan.FullName ?? l.NguoiXacNhan.UserName ?? "Admin") : "Admin"
                })
                .ToListAsync();

            var lichSuThanhToan = lichSuThanhToanRaw.Select(l =>
            {
                var isSuaChua = string.Equals(l.LoaiGiaoDich, "SuaChua", StringComparison.OrdinalIgnoreCase);
                var noiDung = !string.IsNullOrWhiteSpace(l.NoiDungChuyenKhoan)
                    ? l.NoiDungChuyenKhoan!
                    : (isSuaChua ? $"SC{l.YeuCauSuaChuaId} P{l.MaPhong}" : $"HD{l.HoaDonId} P{l.MaPhong}").Trim();

                string? qr = null;
                if (caiDat != null && !string.IsNullOrWhiteSpace(caiDat.MaNganHang) && !string.IsNullOrWhiteSpace(caiDat.SoTaiKhoan))
                {
                    qr = $"https://img.vietqr.io/image/{caiDat.MaNganHang}-{caiDat.SoTaiKhoan}-compact2.png?amount={Math.Round(l.SoTien, 0)}&addInfo={Uri.EscapeDataString(noiDung)}&accountName={Uri.EscapeDataString(caiDat.TenChuTaiKhoan ?? string.Empty)}";
                }

                return new LichSuThanhToanItem
                {
                    LichSuId = l.Id,
                    HoaDonId = l.HoaDonId,
                    YeuCauSuaChuaId = l.YeuCauSuaChuaId,
                    TroId = l.TroId,
                    LoaiGiaoDich = isSuaChua ? "SuaChua" : "HoaDon",
                    LoaiHienThi = isSuaChua ? "Sửa chữa" : "Hóa đơn",
                    MaGiaoDich = !string.IsNullOrWhiteSpace(l.MaGiaoDich) ? l.MaGiaoDich! : $"GD{l.NgayThanhToan:yyyyMMdd}-{l.Id:D5}",
                    MaPhong = l.MaPhong,
                    KhachThue = l.KhachThue,
                    Thang = l.Thang,
                    Nam = l.Nam,
                    NgayLapHoaDon = l.NgayLapHoaDon,
                    NgayThanhToan = l.NgayThanhToan,
                    SoTien = l.SoTien,
                    PhuongThuc = l.PhuongThuc,
                    NguoiXacNhan = l.NguoiXacNhan,
                    GhiChu = l.GhiChu,
                    NoiDungChuyenKhoan = noiDung,
                    QrThanhToanUrl = qr
                };
            }).ToList();

            var model = new LichSuTongHopViewModel
            {
                Tab = tab,
                TroId = troId,
                Thang = thang,
                Nam = nam,
                TuKhoa = tuKhoa,
                LichSuPhong = lichSuPhong,
                LichSuThanhToan = lichSuThanhToan
            };

            return View(model);
        }
    }
}
