using BaiCuoiKy.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using BaiCuoiKy.Models.ViewModel;
using System.Security.Claims;
using System.Text.Encodings.Web;

namespace BaiCuoiKy.Controllers
{
    [Authorize(Roles = "Admin")]
    public class AdminHoaDonController : Controller
    {
        private readonly AppDbContext _context;
        private (DateTime tuNgay, DateTime denNgay, int soNgayTrongThang, int soNgayTinhTien, decimal tienPhongThucTe)
       TinhTienPhongTuNgayNhanDenNgayTao(DateTime? ngayNhanPhong, DateTime ngayTaoHoaDon, decimal giaPhongThang)
        {
            if (!ngayNhanPhong.HasValue)
            {
                ngayNhanPhong = ngayTaoHoaDon;
            }

            var tuNgay = ngayNhanPhong.Value.Date;
            var denNgay = ngayTaoHoaDon.Date;

            if (tuNgay > denNgay)
            {
                return (tuNgay, denNgay, DateTime.DaysInMonth(denNgay.Year, denNgay.Month), 0, 0);
            }

            var soNgayTrongThang = DateTime.DaysInMonth(denNgay.Year, denNgay.Month);

            var soNgayTinhTien = (denNgay - tuNgay).Days + 1;

            var tienTheoNgay = giaPhongThang / soNgayTrongThang;

            var tienPhongThucTe = Math.Round(tienTheoNgay * soNgayTinhTien, 0);

            return (tuNgay, denNgay, soNgayTrongThang, soNgayTinhTien, tienPhongThucTe);
        }

        public AdminHoaDonController(AppDbContext context)
        {
            _context = context;
        }

        private void GhiLichSuHoatDong(string loai, string noiDung, string? link = null)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            var tenNguoiThucHien = User.Identity?.Name ?? "Admin";

            _context.LichSuHoatDongs.Add(new LichSuHoatDong
            {
                LoaiHoatDong = loai,
                NoiDung = noiDung,
                Link = link,
                NguoiThucHienId = userId,
                TenNguoiThucHien = tenNguoiThucHien,
                ThoiGian = DateTime.Now
            });
        }

        private string HienThiTrangThai(string trangThai)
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

        public async Task<IActionResult> Index(int? thang, int? nam, string? trangThai)
        {
            ViewBag.ActiveSection = "hoadon";

            var now = DateTime.Now;
            var allInvoicesQuery = _context.HoaDons.AsQueryable();

            ViewBag.TotalHoaDon = await allInvoicesQuery.CountAsync();
            ViewBag.DaThanhToan = await allInvoicesQuery.CountAsync(h => h.TrangThai == "DaThanhToan");
            ViewBag.ChuaThanhToan = await allInvoicesQuery.CountAsync(h => h.TrangThai == "ChuaThanhToan");
            ViewBag.ChoXacNhan = await allInvoicesQuery.CountAsync(h => h.TrangThai == "ChoXacNhan");
            ViewBag.QuaHan = await allInvoicesQuery.CountAsync(h => h.TrangThai == "QuaHan");
            ViewBag.CanThanhToan = await allInvoicesQuery.CountAsync(h => h.TrangThai == "ChuaThanhToan" || h.TrangThai == "QuaHan");
            ViewBag.HoaDonThangNay = await allInvoicesQuery.CountAsync(h => h.Thang == now.Month && h.Nam == now.Year);
            ViewBag.TongDoanhThu = await allInvoicesQuery.Where(h => h.TrangThai == "DaThanhToan").SumAsync(h => h.TongTien);
            ViewBag.DoanhThuThangNay = await allInvoicesQuery
                .Where(h => h.TrangThai == "DaThanhToan" && h.Thang == now.Month && h.Nam == now.Year)
                .SumAsync(h => h.TongTien);
            ViewBag.TongConNo = await allInvoicesQuery
                .Where(h => h.TrangThai == "ChuaThanhToan" || h.TrangThai == "QuaHan" || h.TrangThai == "ChoXacNhan")
                .SumAsync(h => h.TongTien);

            var query = _context.HoaDons
                .Include(h => h.User)
                .Include(h => h.Tro)
                .AsQueryable();

            if (thang.HasValue)
            {
                query = query.Where(h => h.Thang == thang.Value);
            }

            if (nam.HasValue)
            {
                query = query.Where(h => h.Nam == nam.Value);
            }

            if (!string.IsNullOrEmpty(trangThai))
            {
                if (trangThai == "CanThanhToan")
                {
                    query = query.Where(h => h.TrangThai == "ChuaThanhToan" || h.TrangThai == "QuaHan");
                }
                else
                {
                    query = query.Where(h => h.TrangThai == trangThai);
                }
            }

            ViewBag.Thang = thang;
            ViewBag.Nam = nam;
            ViewBag.TrangThai = trangThai;

            var hoaDons = await query
                .OrderByDescending(h => h.NgayLap)
                .ToListAsync();

            return View(hoaDons);
        }
        [HttpGet]
        public IActionResult Create()
        {
            TempData["Error"] = "Đã bỏ cách tạo hóa đơn theo hợp đồng. Vui lòng tạo hóa đơn từ Sơ đồ phòng hoặc trang Quản lý thu tiền để hệ thống tính tiền phòng theo ngày thực tế ở.";
            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Create(HoaDon model, int hopDongId)
        {
            TempData["Error"] = "Đã bỏ cách tạo hóa đơn theo hợp đồng. Vui lòng dùng chức năng Tạo hóa đơn từ phòng để tính tiền phòng theo ngày thực tế ở.";
            return RedirectToAction(nameof(Index));
        }

        public async Task<IActionResult> Details(int id)
        {
            ViewBag.ActiveSection = "hoadon";

            var hoaDon = await _context.HoaDons
                .Include(h => h.Tro)
                .Include(h => h.User)
                .Include(h => h.HopDong)
                .Include(h => h.ChiSoDienNuoc)
                .Include(h => h.LichSuThanhToans)
                    .ThenInclude(l => l.NguoiXacNhan)
                .FirstOrDefaultAsync(h => h.Id == id);

            if (hoaDon == null)
            {
                return NotFound();
            }

            ViewBag.KhachThue = await _context.KhachThues.FirstOrDefaultAsync(k => k.UserId == hoaDon.UserId);
            ViewBag.CaiDatThanhToan = await GetCaiDatThanhToanAsync();
            if (ViewBag.CaiDatThanhToan != null)
            {
                ViewBag.NoiDungChuyenKhoan = TaoNoiDungChuyenKhoan(hoaDon);
                ViewBag.QrThanhToan = TaoLinkQrThanhToan((CaiDatThanhToan)ViewBag.CaiDatThanhToan, hoaDon);
            }

            return View(hoaDon);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> XacNhanThanhToan(int id, string phuongThuc = "ChuyenKhoan", string? ghiChu = null)
        {
            var hoaDon = await _context.HoaDons
                .Include(h => h.Tro)
                .FirstOrDefaultAsync(h => h.Id == id);

            if (hoaDon == null)
            {
                return NotFound();
            }

            hoaDon.TrangThai = "DaThanhToan";
            hoaDon.NgayThanhToan = DateTime.Now;

            var adminId = User.FindFirstValue(ClaimTypes.NameIdentifier);

            var noiDungChuyenKhoan = $"HD{hoaDon.Id} P{hoaDon.Tro?.MaPhong ?? hoaDon.Tro?.TieuDe ?? hoaDon.Id.ToString()}".Trim();

            _context.LichSuThanhToans.Add(new LichSuThanhToan
            {
                HoaDonId = hoaDon.Id,
                LoaiGiaoDich = "HoaDon",
                MaGiaoDich = $"GD{DateTime.Now:yyyyMMddHHmmss}-HD{hoaDon.Id}",
                NoiDungChuyenKhoan = noiDungChuyenKhoan,
                NgayThanhToan = hoaDon.NgayThanhToan.Value,
                SoTien = hoaDon.TongTien,
                PhuongThuc = string.IsNullOrWhiteSpace(phuongThuc) ? "ChuyenKhoan" : phuongThuc,
                NguoiXacNhanId = adminId,
                GhiChu = string.IsNullOrWhiteSpace(ghiChu)
                    ? $"Admin xác nhận thanh toán hóa đơn #{hoaDon.Id}."
                    : ghiChu
            });

            _context.Notifications.Add(new Notification
            {
                UserId = hoaDon.UserId,
                CreatedAt = DateTime.Now,
                IsRead = false,
                Message = $"Hóa đơn tháng {hoaDon.Thang}/{hoaDon.Nam} đã được xác nhận thanh toán.",
                Url = $"/Khachthue/HoaDonDetails/{hoaDon.Id}"
            });

            GhiLichSuHoatDong(
                "ThanhToan",
                $"Admin đã xác nhận thanh toán hóa đơn #{hoaDon.Id} phòng {hoaDon.Tro?.MaPhong ?? hoaDon.Tro?.TieuDe}.",
                Url.Action("Details", "AdminHoaDon", new { id = hoaDon.Id })
            );

            await _context.SaveChangesAsync();

            TempData["Success"] = "Đã xác nhận thanh toán hóa đơn.";
            return RedirectToAction(nameof(Details), new { id });
        }

        [HttpGet]
        public async Task<IActionResult> InHoaDon(int id)
        {
            ViewBag.ActiveSection = "hoadon";

            var hoaDon = await _context.HoaDons
                .Include(h => h.Tro)
                .Include(h => h.User)
                .Include(h => h.HopDong)
                .Include(h => h.ChiSoDienNuoc)
                .Include(h => h.LichSuThanhToans)
                    .ThenInclude(l => l.NguoiXacNhan)
                .FirstOrDefaultAsync(h => h.Id == id);

            if (hoaDon == null) return NotFound();

            ViewBag.KhachThue = await _context.KhachThues.FirstOrDefaultAsync(k => k.UserId == hoaDon.UserId);
            ViewBag.CaiDatThanhToan = await GetCaiDatThanhToanAsync();
            ViewBag.ThongTinNhaTro = await _context.ThongTinNhaTros.FirstOrDefaultAsync(t => t.DangSuDung);
            ViewBag.TrangThaiHienThi = HienThiTrangThai(hoaDon.TrangThai);

            return View("InHoaDon", hoaDon);
        }

        [HttpGet]
        public async Task<IActionResult> CaiDatThanhToan()
        {
            ViewBag.ActiveSection = "hoadon";

            var model = await GetCaiDatThanhToanAsync() ?? new CaiDatThanhToan
            {
                TenNganHang = "",
                MaNganHang = "",
                SoTaiKhoan = "",
                TenChuTaiKhoan = "",
                DangSuDung = true
            };

            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CaiDatThanhToan(CaiDatThanhToan model)
        {
            ViewBag.ActiveSection = "hoadon";

            if (!ModelState.IsValid) return View(model);

            var current = await GetCaiDatThanhToanAsync();

            if (current == null)
            {
                model.DangSuDung = true;
                model.NgayCapNhat = DateTime.Now;
                _context.CaiDatThanhToans.Add(model);
            }
            else
            {
                current.TenNganHang = model.TenNganHang;
                current.MaNganHang = model.MaNganHang;
                current.SoTaiKhoan = model.SoTaiKhoan;
                current.TenChuTaiKhoan = model.TenChuTaiKhoan;
                current.GhiChu = model.GhiChu;
                current.DangSuDung = true;
                current.NgayCapNhat = DateTime.Now;
            }

            await _context.SaveChangesAsync();
            TempData["Success"] = "Đã lưu cài đặt tài khoản nhận tiền.";
            return RedirectToAction(nameof(CaiDatThanhToan));
        }
        // =====================================================
        // HELPER: KIỂM TRA DỊCH VỤ ĐIỆN / NƯỚC
        // =====================================================
        private bool LaDichVuDien(string tenDichVu)
        {
            return !string.IsNullOrWhiteSpace(tenDichVu)
                   && tenDichVu.ToLower().Contains("điện");
        }

        private bool LaDichVuNuoc(string tenDichVu)
        {
            var lower = tenDichVu?.ToLower() ?? "";
            return lower.Contains("nước") || lower.Contains("nuoc");
        }

        // =====================================================
        // HELPER: LOAD DỮ LIỆU TẠO HÓA ĐƠN THEO PHÒNG
        // =====================================================
        private async Task<CreateHoaDonFromRoomViewModel?> BuildHoaDonFromRoomModel(int troId, int? thang = null, int? nam = null)
        {
            var tro = await _context.Tros
                .Include(t => t.Category)
                .Include(t => t.TroDichVus)
                    .ThenInclude(tdv => tdv.DichVu)
                .FirstOrDefaultAsync(t => t.Id == troId);

            if (tro == null)
            {
                return null;
            }

            var khachThue = await _context.KhachThues
                .Include(k => k.User)
                .FirstOrDefaultAsync(k =>
                    k.TroId == tro.Id &&
                    k.TrangThai == "DangThue");

            if (khachThue == null)
            {
                return new CreateHoaDonFromRoomViewModel
                {
                    TroId = tro.Id,
                    MaPhong = tro.MaPhong,
                    TenPhong = tro.TieuDe,
                    TienPhong = tro.Gia,
                    Thang = thang ?? DateTime.Now.Month,
                    Nam = nam ?? DateTime.Now.Year
                };
            }

            var hopDong = await _context.HopDongs
                .FirstOrDefaultAsync(h =>
                    h.TroId == tro.Id &&
                    h.UserId == khachThue.UserId &&
                    h.TrangThai == "DangHieuLuc");

            var dichVus = tro.TroDichVus?
                .Where(x => x.DichVu != null && x.DichVu.TrangThaiDichVu == TrangThaiDichVu.HoatDong)
                .Select(x => x.DichVu)
                .ToList() ?? new List<DichVu>();
            var ngayTaoHoaDon = DateTime.Now;

            var thangHoaDon = ngayTaoHoaDon.Month;
            var namHoaDon = ngayTaoHoaDon.Year;

            var giaPhongThang = hopDong?.GiaThueHangThang ?? tro.Gia;

            var ngayBatDauTinhTien = hopDong?.NgayBatDau ?? khachThue.NgayVaoO;

            var tienPhongInfo = TinhTienPhongTuNgayNhanDenNgayTao(
                ngayBatDauTinhTien,
                ngayTaoHoaDon,
                giaPhongThang
            );
            var dichVuDien = dichVus.FirstOrDefault(d => LaDichVuDien(d.TenDichVu));
            var dichVuNuoc = dichVus.FirstOrDefault(d => LaDichVuNuoc(d.TenDichVu));

            var tienDichVuKhac = dichVus
                .Where(d => !LaDichVuDien(d.TenDichVu) && !LaDichVuNuoc(d.TenDichVu))
                .Sum(d => d.DonGia);

            var model = new CreateHoaDonFromRoomViewModel
            {
                TroId = tro.Id,
                KhachThueId = khachThue.Id,
                UserId = khachThue.UserId,
                HopDongId = hopDong?.Id,

                MaPhong = tro.MaPhong,
                TenPhong = tro.TieuDe,

                TenKhachThue = khachThue.HoTen,
                SoDienThoai = khachThue.SoDienThoai,
                Email = khachThue.Email,
                NgayVaoO = khachThue.NgayVaoO,

                Thang = thangHoaDon,
                Nam = namHoaDon,

                GiaPhongTheoThang = giaPhongThang,
                TuNgay = tienPhongInfo.tuNgay,
                DenNgay = tienPhongInfo.denNgay,
                SoNgayTrongThang = tienPhongInfo.soNgayTrongThang,
                SoNgayTinhTien = tienPhongInfo.soNgayTinhTien,
                TienPhong = tienPhongInfo.tienPhongThucTe,

                DonGiaDien = dichVuDien?.DonGia ?? 0,
                DonGiaNuoc = dichVuNuoc?.DonGia ?? 0,
                TienDichVuKhac = tienDichVuKhac,

                DichVus = dichVus.Select(d => new HoaDonServiceItemViewModel
                {
                    DichVuId = d.Id,
                    TenDichVu = d.TenDichVu,
                    DonViTinh = d.DonViTinh,
                    DonGia = d.DonGia,
                    LoaiTinh = LaDichVuDien(d.TenDichVu)
                        ? "Dien"
                        : LaDichVuNuoc(d.TenDichVu)
                            ? "Nuoc"
                            : "CoDinh"
                }).ToList()
            };

            return model;
        }

        // =====================================================
        // GET: TẠO HÓA ĐƠN TỪ SƠ ĐỒ PHÒNG
        // =====================================================
        [HttpGet]
        public async Task<IActionResult> CreateFromRoom(int troId)
        {
            ViewBag.ActiveSection = "hoadon";

            var model = await BuildHoaDonFromRoomModel(troId);

            if (model == null)
            {
                return NotFound();
            }

            if (string.IsNullOrWhiteSpace(model.UserId))
            {
                TempData["Error"] = "Phòng này chưa có khách thuê đang ở nên chưa thể tạo hóa đơn.";
                return RedirectToAction("RoomStatus", "Admin");
            }

            return View("CreateFromRoom", model);
        }

        // =====================================================
        // POST: TẠO HÓA ĐƠN TỪ PHÒNG + NHẬP CHỈ SỐ ĐIỆN NƯỚC
        // =====================================================
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateFromRoom(CreateHoaDonFromRoomViewModel model)
        {
            ViewBag.ActiveSection = "hoadon";

            var reloadModel = await BuildHoaDonFromRoomModel(model.TroId, model.Thang, model.Nam);

            if (reloadModel == null)
            {
                return NotFound();
            }

            if (string.IsNullOrWhiteSpace(reloadModel.UserId))
            {
                TempData["Error"] = "Phòng này chưa có khách thuê đang ở nên chưa thể tạo hóa đơn.";
                return RedirectToAction("RoomStatus", "Admin");
            }

            if (model.ChiSoDienMoi < model.ChiSoDienCu)
            {
                ModelState.AddModelError("ChiSoDienMoi", "Chỉ số điện mới không được nhỏ hơn chỉ số điện cũ.");
            }

            if (model.ChiSoNuocMoi < model.ChiSoNuocCu)
            {
                ModelState.AddModelError("ChiSoNuocMoi", "Chỉ số nước mới không được nhỏ hơn chỉ số nước cũ.");
            }

            if (reloadModel.DonGiaDien <= 0)
            {
                ModelState.AddModelError("", "Phòng này chưa gán dịch vụ Điện hoặc đơn giá điện không hợp lệ.");
            }

            if (reloadModel.DonGiaNuoc <= 0)
            {
                ModelState.AddModelError("", "Phòng này chưa gán dịch vụ Nước hoặc đơn giá nước không hợp lệ.");
            }

            var daCoHoaDon = await _context.HoaDons.AnyAsync(h =>
                h.TroId == model.TroId &&
                h.Thang == model.Thang &&
                h.Nam == model.Nam);

            if (daCoHoaDon)
            {
                ModelState.AddModelError("", $"Phòng này đã có hóa đơn tháng {model.Thang}/{model.Nam}.");
            }

            if (!ModelState.IsValid)
            {
                reloadModel.ChiSoDienCu = model.ChiSoDienCu;
                reloadModel.ChiSoDienMoi = model.ChiSoDienMoi;
                reloadModel.ChiSoNuocCu = model.ChiSoNuocCu;
                reloadModel.ChiSoNuocMoi = model.ChiSoNuocMoi;
                reloadModel.GhiChu = model.GhiChu;

                return View("CreateFromRoom", reloadModel);
            }

            int dienTieuThu = model.ChiSoDienMoi - model.ChiSoDienCu;
            int nuocTieuThu = model.ChiSoNuocMoi - model.ChiSoNuocCu;

            decimal tienDien = dienTieuThu * reloadModel.DonGiaDien;
            decimal tienNuoc = nuocTieuThu * reloadModel.DonGiaNuoc;

            var chiSo = new ChiSoDienNuoc
            {
                TroId = model.TroId,
                Thang = model.Thang,
                Nam = model.Nam,

                ChiSoDienCu = model.ChiSoDienCu,
                ChiSoDienMoi = model.ChiSoDienMoi,
                DienTieuThu = dienTieuThu,

                ChiSoNuocCu = model.ChiSoNuocCu,
                ChiSoNuocMoi = model.ChiSoNuocMoi,
                NuocTieuThu = nuocTieuThu,

                NgayNhap = DateTime.Now
            };

            _context.ChiSoDienNuocs.Add(chiSo);
            await _context.SaveChangesAsync();

            var hoaDon = new HoaDon
            {
                HopDongId = reloadModel.HopDongId,
                TroId = model.TroId,
                UserId = reloadModel.UserId,
                ChiSoDienNuocId = chiSo.Id,

                Thang = model.Thang,
                Nam = model.Nam,

                TuNgay = reloadModel.TuNgay,
                DenNgay = reloadModel.DenNgay,

                TienPhong = reloadModel.TienPhong,
                TienDien = tienDien,
                TienNuoc = tienNuoc,
                TienDichVuKhac = reloadModel.TienDichVuKhac,
                TongTien = reloadModel.TienPhong + tienDien + tienNuoc + reloadModel.TienDichVuKhac,

                TrangThai = "ChuaThanhToan",
                NgayLap = DateTime.Now,
                GhiChu = model.GhiChu
            };

            _context.HoaDons.Add(hoaDon);

            var notification = new Notification
            {
                UserId = hoaDon.UserId,
                CreatedAt = DateTime.Now,
                IsRead = false,
                Message = $"Bạn có hóa đơn tháng {hoaDon.Thang}/{hoaDon.Nam} cho phòng '{reloadModel.MaPhong}' với tổng tiền {hoaDon.TongTien:N0} VNĐ.",
                Url = "/Khachthue/HoaDons"
            };

            _context.Notifications.Add(notification);
            GhiLichSuHoatDong(
                "HoaDon",
                $"Admin đã tạo hóa đơn tháng {hoaDon.Thang}/{hoaDon.Nam} cho phòng {reloadModel.MaPhong}.",
                Url.Action("Index", "AdminHoaDon")
            );

            await _context.SaveChangesAsync();

            TempData["Success"] = $"Đã tạo hóa đơn tháng {hoaDon.Thang}/{hoaDon.Nam} cho phòng {reloadModel.MaPhong}.";
            return RedirectToAction("Details", "AdminHoaDon", new { id = hoaDon.Id });
        }
    }
}