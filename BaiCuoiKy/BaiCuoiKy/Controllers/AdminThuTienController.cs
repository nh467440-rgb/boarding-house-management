using BaiCuoiKy.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Net;
using System.Text;

namespace BaiCuoiKy.Controllers
{
    [Authorize(Roles = "Admin")]
    public class AdminThuTienController : Controller
    {
        private readonly AppDbContext _context;

        public AdminThuTienController(AppDbContext context)
        {
            _context = context;
        }

        private static string HienThiTrangThai(string? trangThai)
        {
            return trangThai switch
            {
                "DaThanhToan" => "Đã thanh toán",
                "ChoXacNhan" => "Chờ xác nhận",
                "QuaHan" => "Quá hạn",
                "CanThanhToan" => "Cần thanh toán",
                _ => "Chưa thanh toán"
            };
        }

        private static string ExcelText(string? value)
        {
            value ??= string.Empty;
            return WebUtility.HtmlEncode(value.Replace("\r", " ").Replace("\n", " "));
        }

        private IQueryable<HoaDon> TaoHoaDonQuery(
            int? thang,
            int? nam,
            string? trangThai,
            int? troId,
            string? userId = null,
            DateTime? tuNgay = null,
            DateTime? denNgay = null)
        {
            var query = _context.HoaDons
                .Include(h => h.User)
                .Include(h => h.Tro)
                .AsQueryable();

            if (thang.HasValue && thang.Value > 0)
            {
                query = query.Where(h => h.Thang == thang.Value);
            }

            if (nam.HasValue && nam.Value > 0)
            {
                query = query.Where(h => h.Nam == nam.Value);
            }

            if (troId.HasValue && troId.Value > 0)
            {
                query = query.Where(h => h.TroId == troId.Value);
            }

            if (!string.IsNullOrWhiteSpace(userId))
            {
                query = query.Where(h => h.UserId == userId);
            }

            if (tuNgay.HasValue)
            {
                var start = tuNgay.Value.Date;
                query = query.Where(h => h.NgayLap >= start);
            }

            if (denNgay.HasValue)
            {
                var end = denNgay.Value.Date.AddDays(1);
                query = query.Where(h => h.NgayLap < end);
            }

            if (!string.IsNullOrWhiteSpace(trangThai))
            {
                query = trangThai == "CanThanhToan"
                    ? query.Where(h => h.TrangThai == "ChuaThanhToan" || h.TrangThai == "QuaHan" || h.TrangThai == "ChoXacNhan")
                    : query.Where(h => h.TrangThai == trangThai);
            }

            return query;
        }

        public async Task<IActionResult> Index(int? thang, int? nam, string? trangThai, string? canhBao, int? troId)
        {
            ViewBag.ActiveSection = "thutien";

            var now = DateTime.Now;
            thang ??= now.Month;
            nam ??= now.Year;

            var hoaDonQuery = TaoHoaDonQuery(thang, nam, trangThai, troId);

            var hoaDons = await hoaDonQuery
                .OrderBy(h => h.TrangThai == "ChoXacNhan" ? 0 : h.TrangThai == "QuaHan" ? 1 : h.TrangThai == "ChuaThanhToan" ? 2 : 3)
                .ThenBy(h => h.Tro != null ? h.Tro.MaPhong : string.Empty)
                .ThenByDescending(h => h.NgayLap)
                .ToListAsync();

            var allInvoicesQuery = _context.HoaDons.AsQueryable();
            var baseMonthQuery = _context.HoaDons.Where(h => h.Thang == thang.Value && h.Nam == nam.Value);

            if (troId.HasValue && troId.Value > 0)
            {
                baseMonthQuery = baseMonthQuery.Where(h => h.TroId == troId.Value);
            }

            ViewBag.TotalHoaDon = await allInvoicesQuery.CountAsync();
            ViewBag.DaThanhToan = await allInvoicesQuery.CountAsync(h => h.TrangThai == "DaThanhToan");
            ViewBag.ChuaThanhToan = await allInvoicesQuery.CountAsync(h => h.TrangThai == "ChuaThanhToan");
            ViewBag.ChoXacNhan = await allInvoicesQuery.CountAsync(h => h.TrangThai == "ChoXacNhan");
            ViewBag.QuaHan = await allInvoicesQuery.CountAsync(h => h.TrangThai == "QuaHan");
            ViewBag.CanThanhToan = await allInvoicesQuery.CountAsync(h => h.TrangThai == "ChuaThanhToan" || h.TrangThai == "QuaHan" || h.TrangThai == "ChoXacNhan");
            ViewBag.TongDoanhThu = await allInvoicesQuery.Where(h => h.TrangThai == "DaThanhToan").SumAsync(h => h.TongTien);
            ViewBag.DoanhThuThangNay = await allInvoicesQuery
                .Where(h => h.TrangThai == "DaThanhToan" && h.Thang == now.Month && h.Nam == now.Year)
                .SumAsync(h => h.TongTien);
            ViewBag.TongConNo = await allInvoicesQuery
                .Where(h => h.TrangThai == "ChuaThanhToan" || h.TrangThai == "QuaHan" || h.TrangThai == "ChoXacNhan")
                .SumAsync(h => h.TongTien);

            ViewBag.Thang = thang;
            ViewBag.Nam = nam;
            ViewBag.TrangThai = trangThai;
            ViewBag.CanhBao = canhBao;
            ViewBag.TroId = troId;
            ViewBag.ChoXacNhanThang = await baseMonthQuery.CountAsync(h => h.TrangThai == "ChoXacNhan");
            ViewBag.QuaHanThang = await baseMonthQuery.CountAsync(h => h.TrangThai == "QuaHan");
            ViewBag.ChuaThanhToanThang = await baseMonthQuery.CountAsync(h => h.TrangThai == "ChuaThanhToan");
            ViewBag.DaThu = await baseMonthQuery.CountAsync(h => h.TrangThai == "DaThanhToan");
            ViewBag.TongDaThu = await baseMonthQuery.Where(h => h.TrangThai == "DaThanhToan").SumAsync(h => h.TongTien);
            ViewBag.TongCanThu = await baseMonthQuery
                .Where(h => h.TrangThai == "ChuaThanhToan" || h.TrangThai == "QuaHan" || h.TrangThai == "ChoXacNhan")
                .SumAsync(h => h.TongTien);
            ViewBag.TongDoanhThuThang = await baseMonthQuery.SumAsync(h => h.TongTien);

            var danhSachPhong = await _context.Tros
                .Where(t => !t.IsDeleted)
                .OrderBy(t => t.MaPhong)
                .ToListAsync();

            ViewBag.DanhSachPhong = danhSachPhong;
            ViewBag.PhongDangChon = troId.HasValue && troId.Value > 0
                ? danhSachPhong.FirstOrDefault(t => t.Id == troId.Value)
                : null;

            var phongDangThueIdsQuery = _context.KhachThues
                .Where(k => k.TrangThai == "DangThue" && k.TroId != null)
                .Select(k => k.TroId!.Value)
                .Distinct();

            var phongDangThueIds = await phongDangThueIdsQuery.ToListAsync();
            if (troId.HasValue && troId.Value > 0)
            {
                phongDangThueIds = phongDangThueIds.Where(id => id == troId.Value).ToList();
            }

            var phongDaCoHoaDon = await _context.HoaDons
                .Where(h => h.Thang == thang.Value && h.Nam == nam.Value)
                .Select(h => h.TroId)
                .Distinct()
                .ToListAsync();

            var phongChuaCoHoaDonIds = phongDangThueIds.Except(phongDaCoHoaDon).ToList();

            var warningRoomIds = canhBao == "ChuaCoHoaDon"
                ? phongChuaCoHoaDonIds
                : phongChuaCoHoaDonIds;

            ViewBag.PhongChuaCoHoaDon = phongChuaCoHoaDonIds.Count;
            ViewBag.PhongCanXuLy = await _context.Tros
                .Where(t => warningRoomIds.Contains(t.Id))
                .OrderBy(t => t.MaPhong)
                .ToListAsync();

            if (troId.HasValue && troId.Value > 0)
            {
                var phongNoQuery = _context.HoaDons.Where(h => h.TroId == troId.Value);
                ViewBag.TongNoPhong = await phongNoQuery
                    .Where(h => h.TrangThai == "ChuaThanhToan" || h.TrangThai == "QuaHan" || h.TrangThai == "ChoXacNhan")
                    .SumAsync(h => h.TongTien);
                ViewBag.TongDaThuPhong = await phongNoQuery
                    .Where(h => h.TrangThai == "DaThanhToan")
                    .SumAsync(h => h.TongTien);
                ViewBag.KhachThuePhong = await _context.KhachThues
                    .Include(k => k.User)
                    .FirstOrDefaultAsync(k => k.TroId == troId.Value && k.TrangThai == "DangThue");
            }

            return View(hoaDons);
        }

        public async Task<IActionResult> ChiTietCongNo(int? troId, int? khachThueId, string? userId)
        {
            ViewBag.ActiveSection = "thutien";

            Tro? phong = null;
            KhachThue? khachThue = null;

            if (khachThueId.HasValue && khachThueId.Value > 0)
            {
                khachThue = await _context.KhachThues
                    .Include(k => k.User)
                    .Include(k => k.Tro)
                    .FirstOrDefaultAsync(k => k.Id == khachThueId.Value);
                userId = khachThue?.UserId ?? userId;
                troId ??= khachThue?.TroId;
            }
            else if (!string.IsNullOrWhiteSpace(userId))
            {
                khachThue = await _context.KhachThues
                    .Include(k => k.User)
                    .Include(k => k.Tro)
                    .FirstOrDefaultAsync(k => k.UserId == userId);
                troId ??= khachThue?.TroId;
            }

            if (troId.HasValue && troId.Value > 0)
            {
                phong = await _context.Tros.FirstOrDefaultAsync(t => t.Id == troId.Value);
                khachThue ??= await _context.KhachThues
                    .Include(k => k.User)
                    .Include(k => k.Tro)
                    .FirstOrDefaultAsync(k => k.TroId == troId.Value && k.TrangThai == "DangThue");
                userId ??= khachThue?.UserId;
            }

            if (phong == null && khachThue == null && string.IsNullOrWhiteSpace(userId))
            {
                return RedirectToAction(nameof(Index));
            }

            var hoaDonQuery = _context.HoaDons
                .Include(h => h.User)
                .Include(h => h.Tro)
                .Include(h => h.HopDong)
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(userId))
            {
                hoaDonQuery = hoaDonQuery.Where(h => h.UserId == userId);
            }
            else if (troId.HasValue && troId.Value > 0)
            {
                hoaDonQuery = hoaDonQuery.Where(h => h.TroId == troId.Value);
            }

            var hoaDons = await hoaDonQuery
                .OrderByDescending(h => h.Nam)
                .ThenByDescending(h => h.Thang)
                .ThenByDescending(h => h.NgayLap)
                .ToListAsync();

            var hopDongQuery = _context.HopDongs
                .Include(h => h.Tro)
                .Include(h => h.KhachThue)
                .AsQueryable();

            if (khachThue?.Id > 0)
            {
                hopDongQuery = hopDongQuery.Where(h => h.KhachThueId == khachThue.Id || h.UserId == khachThue.UserId);
            }
            else if (!string.IsNullOrWhiteSpace(userId))
            {
                hopDongQuery = hopDongQuery.Where(h => h.UserId == userId);
            }
            else if (troId.HasValue && troId.Value > 0)
            {
                hopDongQuery = hopDongQuery.Where(h => h.TroId == troId.Value);
            }

            var hopDongs = await hopDongQuery
                .OrderByDescending(h => h.TrangThai == "DangHieuLuc")
                .ThenByDescending(h => h.NgayBatDau)
                .ToListAsync();

            ViewBag.Phong = phong;
            ViewBag.KhachThue = khachThue;
            ViewBag.HopDongs = hopDongs;
            ViewBag.TongHoaDon = hoaDons.Count;
            ViewBag.TongDaThanhToan = hoaDons.Where(h => h.TrangThai == "DaThanhToan").Sum(h => h.TongTien);
            ViewBag.TongConNo = hoaDons.Where(h => h.TrangThai == "ChuaThanhToan" || h.TrangThai == "QuaHan" || h.TrangThai == "ChoXacNhan").Sum(h => h.TongTien);
            ViewBag.SoHoaDonConNo = hoaDons.Count(h => h.TrangThai == "ChuaThanhToan" || h.TrangThai == "QuaHan" || h.TrangThai == "ChoXacNhan");
            ViewBag.TroId = troId;
            ViewBag.UserId = userId;

            return View(hoaDons);
        }

        public async Task<IActionResult> XuatExcelHoaDon(int? thang, int? nam, string? trangThai, int? troId, string? userId)
        {
            var hoaDons = await TaoHoaDonQuery(thang, nam, trangThai, troId, userId)
                .OrderBy(h => h.Tro != null ? h.Tro.MaPhong : string.Empty)
                .ThenBy(h => h.Nam)
                .ThenBy(h => h.Thang)
                .ToListAsync();

            var html = TaoExcelHoaDonHtml(hoaDons, "DANH SÁCH HÓA ĐƠN");
            var bytes = Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(html)).ToArray();
            var fileName = $"DanhSachHoaDon_{DateTime.Now:yyyyMMdd_HHmm}.xls";
            return File(bytes, "application/vnd.ms-excel", fileName);
        }

        public async Task<IActionResult> XuatExcelDoanhThu(
            string? kieuKy,
            int? thang,
            int? nam,
            DateTime? tuNgay,
            DateTime? denNgay,
            int? troId,
            string? trangThai)
        {
            var now = DateTime.Now;
            kieuKy = string.IsNullOrWhiteSpace(kieuKy) ? "Thang" : kieuKy;
            thang ??= now.Month;
            nam ??= now.Year;

            var query = _context.HoaDons
                .Include(h => h.User)
                .Include(h => h.Tro)
                .AsQueryable();

            if (kieuKy == "Ngay")
            {
                tuNgay ??= now.Date;
                denNgay ??= now.Date;
                var start = tuNgay.Value.Date;
                var end = denNgay.Value.Date.AddDays(1);
                query = query.Where(h => h.NgayLap >= start && h.NgayLap < end);
            }
            else if (kieuKy == "Nam")
            {
                query = query.Where(h => h.Nam == nam.Value);
            }
            else
            {
                query = query.Where(h => h.Thang == thang.Value && h.Nam == nam.Value);
            }

            if (troId.HasValue && troId.Value > 0)
            {
                query = query.Where(h => h.TroId == troId.Value);
            }

            if (!string.IsNullOrWhiteSpace(trangThai))
            {
                query = query.Where(h => h.TrangThai == trangThai);
            }

            var hoaDons = await query
                .OrderBy(h => h.Tro != null ? h.Tro.MaPhong : string.Empty)
                .ThenBy(h => h.Nam)
                .ThenBy(h => h.Thang)
                .ToListAsync();

            var tieuDe = kieuKy == "Ngay"
                ? $"THỐNG KÊ DOANH THU TỪ {tuNgay:dd/MM/yyyy} ĐẾN {denNgay:dd/MM/yyyy}"
                : kieuKy == "Nam"
                    ? $"THỐNG KÊ DOANH THU NĂM {nam}"
                    : $"THỐNG KÊ DOANH THU THÁNG {thang}/{nam}";

            var html = TaoExcelHoaDonHtml(hoaDons, tieuDe, true);
            var bytes = Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(html)).ToArray();
            var fileName = $"DoanhThu_{DateTime.Now:yyyyMMdd_HHmm}.xls";
            return File(bytes, "application/vnd.ms-excel", fileName);
        }

        private string TaoExcelHoaDonHtml(List<HoaDon> hoaDons, string tieuDe, bool kemTongHop = false)
        {
            var sb = new StringBuilder();
            sb.AppendLine("<html><head><meta charset='utf-8'></head><body>");
            sb.AppendLine($"<h2>{ExcelText(tieuDe)}</h2>");

            if (kemTongHop)
            {
                var tongTien = hoaDons.Sum(h => h.TongTien);
                var daThu = hoaDons.Where(h => h.TrangThai == "DaThanhToan").Sum(h => h.TongTien);
                var conNo = hoaDons.Where(h => h.TrangThai != "DaThanhToan").Sum(h => h.TongTien);
                sb.AppendLine("<table border='1'>");
                sb.AppendLine("<tr><th>Tổng hóa đơn</th><th>Tổng tiền</th><th>Đã thu</th><th>Còn nợ/chờ xử lý</th></tr>");
                sb.AppendLine($"<tr><td>{hoaDons.Count}</td><td>{tongTien:N0}</td><td>{daThu:N0}</td><td>{conNo:N0}</td></tr>");
                sb.AppendLine("</table><br/>");
            }

            sb.AppendLine("<table border='1'>");
            sb.AppendLine("<tr>");
            sb.AppendLine("<th>Mã HĐ</th><th>Khách thuê</th><th>Email</th><th>Phòng</th><th>Kỳ</th><th>Ngày lập</th><th>Tiền phòng</th><th>Điện</th><th>Nước</th><th>Dịch vụ khác</th><th>Tổng tiền</th><th>Trạng thái</th><th>Ngày thanh toán</th><th>Ghi chú</th>");
            sb.AppendLine("</tr>");

            foreach (var h in hoaDons)
            {
                sb.AppendLine("<tr>");
                sb.AppendLine($"<td>HD{h.Id}</td>");
                sb.AppendLine($"<td>{ExcelText(h.User?.FullName ?? h.User?.UserName ?? "Khách thuê")}</td>");
                sb.AppendLine($"<td>{ExcelText(h.User?.Email ?? string.Empty)}</td>");
                sb.AppendLine($"<td>{ExcelText(h.Tro?.MaPhong ?? h.Tro?.TieuDe ?? "-")}</td>");
                sb.AppendLine($"<td>{h.Thang}/{h.Nam}</td>");
                sb.AppendLine($"<td>{h.NgayLap:dd/MM/yyyy}</td>");
                sb.AppendLine($"<td>{h.TienPhong:N0}</td>");
                sb.AppendLine($"<td>{h.TienDien:N0}</td>");
                sb.AppendLine($"<td>{h.TienNuoc:N0}</td>");
                sb.AppendLine($"<td>{h.TienDichVuKhac:N0}</td>");
                sb.AppendLine($"<td>{h.TongTien:N0}</td>");
                sb.AppendLine($"<td>{ExcelText(HienThiTrangThai(h.TrangThai))}</td>");
                sb.AppendLine($"<td>{(h.NgayThanhToan.HasValue ? h.NgayThanhToan.Value.ToString("dd/MM/yyyy") : string.Empty)}</td>");
                sb.AppendLine($"<td>{ExcelText(h.GhiChu)}</td>");
                sb.AppendLine("</tr>");
            }

            sb.AppendLine("</table>");
            sb.AppendLine("</body></html>");
            return sb.ToString();
        }

        public async Task<IActionResult> InThongKeDoanhThu(
            string? kieuKy,
            int? thang,
            int? nam,
            DateTime? tuNgay,
            DateTime? denNgay,
            int? troId,
            string? trangThai)
        {
            ViewBag.ActiveSection = "overview";

            var now = DateTime.Now;
            kieuKy = string.IsNullOrWhiteSpace(kieuKy) ? "Thang" : kieuKy;
            thang ??= now.Month;
            nam ??= now.Year;

            var query = _context.HoaDons
                .Include(h => h.User)
                .Include(h => h.Tro)
                .AsQueryable();

            if (kieuKy == "Ngay")
            {
                tuNgay ??= now.Date;
                denNgay ??= now.Date;
                var start = tuNgay.Value.Date;
                var end = denNgay.Value.Date.AddDays(1).AddTicks(-1);
                query = query.Where(h => h.NgayLap >= start && h.NgayLap <= end);
            }
            else if (kieuKy == "Nam")
            {
                query = query.Where(h => h.Nam == nam.Value);
            }
            else
            {
                query = query.Where(h => h.Thang == thang.Value && h.Nam == nam.Value);
            }

            if (troId.HasValue && troId.Value > 0)
            {
                query = query.Where(h => h.TroId == troId.Value);
            }

            if (!string.IsNullOrWhiteSpace(trangThai))
            {
                query = query.Where(h => h.TrangThai == trangThai);
            }

            var hoaDons = await query
                .OrderBy(h => h.Tro != null ? h.Tro.MaPhong : string.Empty)
                .ThenBy(h => h.NgayLap)
                .ToListAsync();

            ViewBag.KieuKy = kieuKy;
            ViewBag.Thang = thang;
            ViewBag.Nam = nam;
            ViewBag.TuNgay = tuNgay;
            ViewBag.DenNgay = denNgay;
            ViewBag.TroId = troId;
            ViewBag.TrangThai = trangThai;
            ViewBag.TongHoaDon = hoaDons.Count;
            ViewBag.TongDoanhThu = hoaDons.Sum(h => h.TongTien);
            ViewBag.TongDaThu = hoaDons.Where(h => h.TrangThai == "DaThanhToan").Sum(h => h.TongTien);
            ViewBag.TongConNo = hoaDons.Where(h => h.TrangThai != "DaThanhToan").Sum(h => h.TongTien);
            ViewBag.TienPhong = hoaDons.Sum(h => h.TienPhong);
            ViewBag.TienDien = hoaDons.Sum(h => h.TienDien);
            ViewBag.TienNuoc = hoaDons.Sum(h => h.TienNuoc);
            ViewBag.TienDichVuKhac = hoaDons.Sum(h => h.TienDichVuKhac);

            return View(hoaDons);
        }
    }
}
