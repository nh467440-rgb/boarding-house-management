using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using System.Text.Encodings.Web;
using BaiCuoiKy.Models;
using BaiCuoiKy.Models.ViewModel;

namespace BaiCuoiKy.Controllers
{
    [Authorize(Roles = "Khachthue")]
    public class KhachthueController : Controller
    {
        private readonly AppDbContext _context;

        public KhachthueController(AppDbContext context)
        {
            _context = context;
        }

        private string? GetCurrentUserId()
        {
            return User.FindFirstValue(ClaimTypes.NameIdentifier);
        }

        private async Task<KhachThue?> GetCurrentKhachThueAsync(string userId)
        {
            return await _context.KhachThues
                .Include(k => k.User)
                .Include(k => k.Tro)
                    .ThenInclude(t => t.AnhPhongs)
                .Include(k => k.Tro)
                    .ThenInclude(t => t.Category)
                .Include(k => k.Tro)
                    .ThenInclude(t => t.TroDichVus)
                        .ThenInclude(tdv => tdv.DichVu)
                .FirstOrDefaultAsync(k => k.UserId == userId && k.TrangThai == "DangThue");
        }


        private string HienThiTrangThaiHoaDon(string trangThai)
        {
            return trangThai switch
            {
                "DaThanhToan" => "Đã thanh toán",
                "ChoXacNhan" => "Chờ xác nhận",
                "QuaHan" => "Quá hạn",
                _ => "Chưa thanh toán"
            };
        }

        private async Task<CaiDatThanhToan?> GetCaiDatThanhToanAsync()
        {
            return await _context.CaiDatThanhToans
                .Where(c => c.DangSuDung)
                .OrderByDescending(c => c.NgayCapNhat)
                .FirstOrDefaultAsync();
        }

        private string TaoNoiDungChuyenKhoan(HoaDon hoaDon)
        {
            return $"HD{hoaDon.Id} P{hoaDon.Tro?.MaPhong ?? hoaDon.TroId.ToString()} T{hoaDon.Thang}-{hoaDon.Nam}";
        }

        private string TaoLinkQrThanhToan(CaiDatThanhToan caiDat, HoaDon hoaDon)
        {
            var bank = UrlEncoder.Default.Encode(caiDat.MaNganHang.Trim());
            var account = UrlEncoder.Default.Encode(caiDat.SoTaiKhoan.Trim());
            var accountName = UrlEncoder.Default.Encode(caiDat.TenChuTaiKhoan.Trim());
            var addInfo = UrlEncoder.Default.Encode(TaoNoiDungChuyenKhoan(hoaDon));
            var amount = ((long)hoaDon.TongTien).ToString();

            return $"https://img.vietqr.io/image/{bank}-{account}-compact2.png?amount={amount}&addInfo={addInfo}&accountName={accountName}";
        }

        private string TaoNoiDungChuyenKhoanSuaChua(YeuCauSuaChua yeuCau)
        {
            return $"SC{yeuCau.Id} P{yeuCau.Tro?.MaPhong ?? yeuCau.TroId.ToString()}";
        }

        private string TaoLinkQrThanhToanSuaChua(CaiDatThanhToan caiDat, YeuCauSuaChua yeuCau)
        {
            var bank = UrlEncoder.Default.Encode(caiDat.MaNganHang.Trim());
            var account = UrlEncoder.Default.Encode(caiDat.SoTaiKhoan.Trim());
            var accountName = UrlEncoder.Default.Encode(caiDat.TenChuTaiKhoan.Trim());
            var addInfo = UrlEncoder.Default.Encode(TaoNoiDungChuyenKhoanSuaChua(yeuCau));
            var amount = ((long)yeuCau.ChiPhiSuaChua).ToString();

            return $"https://img.vietqr.io/image/{bank}-{account}-compact2.png?amount={amount}&addInfo={addInfo}&accountName={accountName}";
        }

        private void SetKhachThueLayoutInfo(KhachThue? khachThue = null)
        {
            string name = khachThue?.HoTen
                          ?? User.Identity?.Name
                          ?? "Khách thuê";

            ViewBag.UserName = name;
            ViewBag.UserRole = "Khách thuê";

            var parts = name.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);

            string initials = "KT";

            if (parts.Length >= 2)
            {
                var nearLastName = parts[parts.Length - 2];
                var lastName = parts[parts.Length - 1];

                initials = (nearLastName[0].ToString() + lastName[0].ToString()).ToUpper();
            }
            else if (parts.Length == 1 && parts[0].Length > 0)
            {
                initials = parts[0].Substring(0, Math.Min(2, parts[0].Length)).ToUpper();
            }

            ViewBag.UserInitials = initials;
        }

        // Dashboard khách thuê
        public async Task<IActionResult> Dashboard()
        {
            ViewBag.ActiveSection = "khach-dashboard";

            var userId = GetCurrentUserId();
            if (string.IsNullOrEmpty(userId)) return RedirectToAction("Login", "Account");

            var khachThue = await GetCurrentKhachThueAsync(userId);
            SetKhachThueLayoutInfo(khachThue);

            var hopDong = await _context.HopDongs
                .Include(h => h.Tro)
                .Where(h => h.UserId == userId && h.TrangThai == "DangHieuLuc")
                .OrderByDescending(h => h.NgayTao)
                .FirstOrDefaultAsync();

            var hoaDonChuaThanhToan = await _context.HoaDons
                .Include(h => h.Tro)
                .Where(h => h.UserId == userId && h.TrangThai != "DaThanhToan")
                .OrderByDescending(h => h.TrangThai == "ChoXacNhan")
                .ThenByDescending(h => h.Nam)
                .ThenByDescending(h => h.Thang)
                .ToListAsync();

            ViewBag.KhachThue = khachThue;
            ViewBag.HopDong = hopDong;
            ViewBag.SoHoaDonChuaThanhToan = hoaDonChuaThanhToan.Count;
            ViewBag.TongTienCanThanhToan = hoaDonChuaThanhToan.Sum(h => h.TongTien);
            ViewBag.HoaDonGanDay = await _context.HoaDons
                .Include(h => h.Tro)
                .Where(h => h.UserId == userId)
                .OrderByDescending(h => h.Nam)
                .ThenByDescending(h => h.Thang)
                .Take(3)
                .ToListAsync();

            var hoaDonCanThanhToanDauTien = hoaDonChuaThanhToan
                .FirstOrDefault(h => h.TrangThai == "ChuaThanhToan" || h.TrangThai == "QuaHan");

            ViewBag.HoaDonCanThanhToanDauTien = hoaDonCanThanhToanDauTien;
            ViewBag.CaiDatThanhToan = await GetCaiDatThanhToanAsync();

            if (hoaDonCanThanhToanDauTien != null && ViewBag.CaiDatThanhToan != null)
            {
                ViewBag.NoiDungChuyenKhoan = TaoNoiDungChuyenKhoan(hoaDonCanThanhToanDauTien);
                ViewBag.QrThanhToan = TaoLinkQrThanhToan((CaiDatThanhToan)ViewBag.CaiDatThanhToan, hoaDonCanThanhToanDauTien);
            }

            return View();
        }

        // Thông tin phòng đang thuê
        public async Task<IActionResult> MyRoom()
        {
            ViewBag.ActiveSection = "khach-room";

            var userId = GetCurrentUserId();
            if (string.IsNullOrEmpty(userId)) return RedirectToAction("Login", "Account");

            var khachThue = await GetCurrentKhachThueAsync(userId);
            SetKhachThueLayoutInfo(khachThue);

            return View(khachThue);
        }

        // Hợp đồng của tôi
        public async Task<IActionResult> MyContract()
        {
            ViewBag.ActiveSection = "khach-contract";

            var userId = GetCurrentUserId();
            if (string.IsNullOrEmpty(userId)) return RedirectToAction("Login", "Account");

            var khachThue = await GetCurrentKhachThueAsync(userId);
            SetKhachThueLayoutInfo(khachThue);

            var hopDong = await _context.HopDongs
                .Include(h => h.Tro)
                .Include(h => h.KhachThue)
                .Where(h => h.UserId == userId)
                .OrderByDescending(h => h.TrangThai == "DangHieuLuc")
                .ThenByDescending(h => h.NgayTao)
                .FirstOrDefaultAsync();

            return View(hopDong);
        }

        // Thông tin cá nhân khách thuê
        public async Task<IActionResult> Profile()
        {
            ViewBag.ActiveSection = "khach-profile";

            var userId = GetCurrentUserId();
            if (string.IsNullOrEmpty(userId)) return RedirectToAction("Login", "Account");

            var khachThue = await GetCurrentKhachThueAsync(userId);
            SetKhachThueLayoutInfo(khachThue);

            return View(khachThue);
        }

        // Chi tiết hóa đơn của khách thuê
        public async Task<IActionResult> HoaDonDetails(int id)
        {
            ViewBag.ActiveSection = "khach-invoices";

            var userId = GetCurrentUserId();
            if (string.IsNullOrEmpty(userId)) return RedirectToAction("Login", "Account");

            var khachThue = await GetCurrentKhachThueAsync(userId);
            SetKhachThueLayoutInfo(khachThue);

            var hoaDon = await _context.HoaDons
                .Include(h => h.Tro)
                .Include(h => h.HopDong)
                .Include(h => h.User)
                .Include(h => h.ChiSoDienNuoc)
                .Include(h => h.LichSuThanhToans)
                    .ThenInclude(l => l.NguoiXacNhan)
                .FirstOrDefaultAsync(h => h.Id == id && h.UserId == userId);

            if (hoaDon == null) return NotFound();

            ViewBag.KhachThue = khachThue;
            ViewBag.CaiDatThanhToan = await GetCaiDatThanhToanAsync();
            if (ViewBag.CaiDatThanhToan != null)
            {
                ViewBag.NoiDungChuyenKhoan = TaoNoiDungChuyenKhoan(hoaDon);
                ViewBag.QrThanhToan = TaoLinkQrThanhToan((CaiDatThanhToan)ViewBag.CaiDatThanhToan, hoaDon);
            }
            ViewBag.TrangThaiHienThi = HienThiTrangThaiHoaDon(hoaDon.TrangThai);

            return View(hoaDon);
        }

        // Trang danh sách yêu thích
        public async Task<IActionResult> Favorites()
        {
            var userId = GetCurrentUserId();
            if (string.IsNullOrEmpty(userId)) return RedirectToAction("Login", "Account");

            var khachThue = await GetCurrentKhachThueAsync(userId);
            SetKhachThueLayoutInfo(khachThue);

            var favorites = await _context.Favorites
                .Where(f => f.UserId == userId)
                .Include(f => f.Tro)
                    .ThenInclude(t => t.AnhPhongs)
                .Select(f => f.Tro)
                .ToListAsync();

            return View(favorites);
        }

        // Trang quản lý đặt phòng cũ, giữ lại nếu sau này bạn dùng lại
        public async Task<IActionResult> Bookings()
        {
            var userId = GetCurrentUserId();
            if (string.IsNullOrEmpty(userId)) return RedirectToAction("Login", "Account");

            var khachThue = await GetCurrentKhachThueAsync(userId);
            SetKhachThueLayoutInfo(khachThue);

            var danhSachDatPhong = await _context.Bookings
                .Include(b => b.Tro)
                .Include(b => b.User)
                .Where(b => b.UserId == userId)
                .OrderByDescending(b => b.NgayDat)
                .ToListAsync();

            return View(danhSachDatPhong);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ConfirmPayment(int bookingId)
        {
            var userId = GetCurrentUserId();

            var booking = await _context.Bookings
                .FirstOrDefaultAsync(b => b.Id == bookingId && b.UserId == userId);

            if (booking == null) return NotFound();

            booking.TrangThai = "ChoXacNhan";
            await _context.SaveChangesAsync();

            TempData["Success"] = "Đã gửi xác nhận thanh toán. Vui lòng chờ Admin kiểm tra tài khoản!";
            return RedirectToAction("Bookings");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ConfirmCheckout(int bookingId, DateTime NgayTra)
        {
            var userId = GetCurrentUserId();

            var booking = await _context.Bookings
                .Include(b => b.Tro)
                .FirstOrDefaultAsync(b => b.Id == bookingId && b.UserId == userId);

            if (booking == null) return NotFound();

            double duration = (NgayTra - booking.NgayNhan).TotalDays;
            booking.TrangThai = "ChoXacNhanTraPhong";

            if (booking.Tro != null)
            {
                var notification = new Notification
                {
                    UserId = booking.Tro.UserId,
                    CreatedAt = DateTime.Now,
                    IsRead = false,
                    Message = $"🔔 Yêu cầu trả phòng: '{booking.Tro.TieuDe}'. Ngày trả: {NgayTra:dd/MM/yyyy}. " +
                              (duration < 30 ? "⚠️ Cảnh báo: Ở chưa đủ 1 tháng (mất cọc)." : "✅ Đã ở đủ trên 1 tháng."),
                    Url = "/Admin/Dashboard?section=overview"
                };

                _context.Notifications.Add(notification);
            }

            await _context.SaveChangesAsync();

            TempData["Success"] = "Yêu cầu trả phòng đã được gửi! Admin sẽ sớm liên hệ xác nhận bàn giao.";
            return RedirectToAction("Bookings");
        }

        // Trang hóa đơn của khách thuê
        public async Task<IActionResult> HoaDons()
        {
            ViewBag.ActiveSection = "khach-invoices";

            var userId = GetCurrentUserId();
            if (string.IsNullOrEmpty(userId)) return RedirectToAction("Login", "Account");

            var khachThue = await GetCurrentKhachThueAsync(userId);
            SetKhachThueLayoutInfo(khachThue);

            var hoaDons = await _context.HoaDons
                .Include(h => h.Tro)
                .Include(h => h.ChiSoDienNuoc)
                .Where(h => h.UserId == userId)
                .OrderByDescending(h => h.Nam)
                .ThenByDescending(h => h.Thang)
                .ThenByDescending(h => h.NgayLap)
                .ToListAsync();

            return View(hoaDons);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> GuiXacNhanThanhToanHoaDon(int id)
        {
            var userId = GetCurrentUserId();
            if (string.IsNullOrEmpty(userId)) return RedirectToAction("Login", "Account");

            var hoaDon = await _context.HoaDons
                .Include(h => h.Tro)
                .FirstOrDefaultAsync(h => h.Id == id && h.UserId == userId);

            if (hoaDon == null) return NotFound();

            if (hoaDon.TrangThai == "DaThanhToan")
            {
                TempData["Success"] = "Hóa đơn này đã được xác nhận thanh toán.";
                return RedirectToAction(nameof(HoaDonDetails), new { id });
            }

            hoaDon.TrangThai = "ChoXacNhan";
            hoaDon.NgayKhachGuiXacNhan = DateTime.Now;

            var adminId = hoaDon.Tro?.UserId;
            if (!string.IsNullOrWhiteSpace(adminId))
            {
                _context.Notifications.Add(new Notification
                {
                    UserId = adminId,
                    CreatedAt = DateTime.Now,
                    IsRead = false,
                    Message = $"Khách thuê đã gửi xác nhận thanh toán hóa đơn #{hoaDon.Id} tháng {hoaDon.Thang}/{hoaDon.Nam}.",
                    Url = $"/AdminHoaDon/Details/{hoaDon.Id}"
                });
            }

            await _context.SaveChangesAsync();

            TempData["Success"] = "Đã gửi xác nhận thanh toán. Vui lòng chờ Admin kiểm tra và xác nhận.";
            return RedirectToAction(nameof(HoaDonDetails), new { id });
        }

        [HttpGet]
        public async Task<IActionResult> InHoaDon(int id)
        {
            ViewBag.ActiveSection = "khach-invoices";

            var userId = GetCurrentUserId();
            if (string.IsNullOrEmpty(userId)) return RedirectToAction("Login", "Account");

            var khachThue = await GetCurrentKhachThueAsync(userId);
            SetKhachThueLayoutInfo(khachThue);

            var hoaDon = await _context.HoaDons
                .Include(h => h.Tro)
                .Include(h => h.User)
                .Include(h => h.HopDong)
                .Include(h => h.ChiSoDienNuoc)
                .Include(h => h.LichSuThanhToans)
                    .ThenInclude(l => l.NguoiXacNhan)
                .FirstOrDefaultAsync(h => h.Id == id && h.UserId == userId);

            if (hoaDon == null) return NotFound();

            ViewBag.KhachThue = khachThue;
            ViewBag.CaiDatThanhToan = await GetCaiDatThanhToanAsync();
            ViewBag.ThongTinNhaTro = await _context.ThongTinNhaTros.FirstOrDefaultAsync(t => t.DangSuDung);
            ViewBag.TrangThaiHienThi = HienThiTrangThaiHoaDon(hoaDon.TrangThai);

            return View("~/Views/AdminHoaDon/InHoaDon.cshtml", hoaDon);
        }


        // Yêu cầu sửa chữa của khách thuê
        [HttpGet]
        public async Task<IActionResult> YeuCauSuaChua()
        {
            ViewBag.ActiveSection = "khach-repair";

            var userId = GetCurrentUserId();
            if (string.IsNullOrEmpty(userId)) return RedirectToAction("Login", "Account");

            var khachThue = await GetCurrentKhachThueAsync(userId);
            SetKhachThueLayoutInfo(khachThue);

            var danhSachYeuCau = await _context.YeuCauSuaChuas
                .Include(y => y.Tro)
                .Include(y => y.KhachThue)
                .Where(y => y.UserId == userId)
                .OrderByDescending(y => y.NgayGui)
                .ToListAsync();

            ViewBag.KhachThue = khachThue;
            ViewBag.YeuCauMoi = new CreateYeuCauSuaChuaViewModel
            {
                TroId = khachThue?.TroId ?? 0
            };

            var caiDatThanhToan = await GetCaiDatThanhToanAsync();
            ViewBag.CaiDatThanhToan = caiDatThanhToan;

            var qrLinks = new Dictionary<int, string>();
            var noiDungChuyenKhoan = new Dictionary<int, string>();

            if (caiDatThanhToan != null)
            {
                foreach (var yeuCau in danhSachYeuCau.Where(y => y.CanKhachThanhToan && y.ChiPhiSuaChua > 0 && y.TrangThai != "DaThanhToan" && y.TrangThai != "HoanThanh" && y.TrangThai != "Huy"))
                {
                    qrLinks[yeuCau.Id] = TaoLinkQrThanhToanSuaChua(caiDatThanhToan, yeuCau);
                    noiDungChuyenKhoan[yeuCau.Id] = TaoNoiDungChuyenKhoanSuaChua(yeuCau);
                }
            }

            ViewBag.QrSuaChua = qrLinks;
            ViewBag.NoiDungSuaChua = noiDungChuyenKhoan;

            return View(danhSachYeuCau);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> GuiYeuCauSuaChua(CreateYeuCauSuaChuaViewModel model)
        {
            var userId = GetCurrentUserId();
            if (string.IsNullOrEmpty(userId)) return RedirectToAction("Login", "Account");

            var khachThue = await GetCurrentKhachThueAsync(userId);
            if (khachThue == null || khachThue.TroId == null)
            {
                TempData["Error"] = "Tài khoản này chưa có phòng đang thuê nên không thể gửi yêu cầu sửa chữa.";
                return RedirectToAction(nameof(YeuCauSuaChua));
            }

            if (!ModelState.IsValid)
            {
                TempData["Error"] = "Vui lòng nhập đầy đủ tiêu đề và nội dung yêu cầu sửa chữa.";
                return RedirectToAction(nameof(YeuCauSuaChua));
            }

            var yeuCau = new YeuCauSuaChua
            {
                TroId = khachThue.TroId.Value,
                KhachThueId = khachThue.Id,
                UserId = userId,
                TieuDe = model.TieuDe.Trim(),
                NoiDung = model.NoiDung.Trim(),
                TrangThai = "Moi",
                NgayGui = DateTime.Now
            };

            _context.YeuCauSuaChuas.Add(yeuCau);
            await _context.SaveChangesAsync();

            TempData["Success"] = "Đã gửi yêu cầu sửa chữa. Admin sẽ tiếp nhận và phản hồi báo giá nếu phát sinh chi phí.";
            return RedirectToAction(nameof(YeuCauSuaChua));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> GuiXacNhanThanhToanSuaChua(int id)
        {
            var userId = GetCurrentUserId();
            if (string.IsNullOrEmpty(userId)) return RedirectToAction("Login", "Account");

            var yeuCau = await _context.YeuCauSuaChuas
                .FirstOrDefaultAsync(y => y.Id == id && y.UserId == userId);

            if (yeuCau == null) return NotFound();

            if (!yeuCau.CanKhachThanhToan || yeuCau.ChiPhiSuaChua <= 0)
            {
                TempData["Error"] = "Yêu cầu này không cần khách thanh toán chi phí sửa chữa.";
                return RedirectToAction(nameof(YeuCauSuaChua));
            }

            if (yeuCau.TrangThai == "DaThanhToan" || yeuCau.TrangThai == "HoanThanh")
            {
                TempData["Success"] = "Chi phí sửa chữa này đã được xác nhận thanh toán.";
                return RedirectToAction(nameof(YeuCauSuaChua));
            }

            yeuCau.TrangThai = "ChoXacNhanThanhToan";
            yeuCau.NgayKhachGuiXacNhan = DateTime.Now;

            await _context.SaveChangesAsync();

            TempData["Success"] = "Đã gửi xác nhận thanh toán chi phí sửa chữa. Vui lòng chờ Admin kiểm tra.";
            return RedirectToAction(nameof(YeuCauSuaChua));
        }

    }
}