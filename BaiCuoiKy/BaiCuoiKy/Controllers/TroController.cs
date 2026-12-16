using BaiCuoiKy.Models;
using BaiCuoiKy.Models.ViewModel;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using System.Text.Encodings.Web;

namespace BaiCuoiKy.Controllers
{
    public class TroController : Controller
    {
        private readonly AppDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;

        public TroController(AppDbContext context, UserManager<ApplicationUser> userManager)
        {
            _context = context;
            _userManager = userManager;
        }
        // =========================================================
        // DANH SÁCH PHÒNG - ADMIN
        // /Tro
        // =========================================================
        [HttpGet]
        [Authorize(Roles = "Admin")]
        public IActionResult Index()
        {
            return RedirectToAction("Dashboard", "Admin", new
            {
                section = "rooms"
            });
        }
        private async Task<CaiDatThanhToan?> GetCaiDatThanhToanAsync()
        {
            return await _context.CaiDatThanhToans
                .Where(c => c.DangSuDung)
                .OrderByDescending(c => c.NgayCapNhat)
                .FirstOrDefaultAsync();
        }

        private string TaoNoiDungChuyenKhoanCoc(Tro tro, string? userId, string? soDienThoai = null)
        {
            var maNguoiGui = !string.IsNullOrWhiteSpace(soDienThoai)
                ? soDienThoai.Trim()
                : (string.IsNullOrWhiteSpace(userId) ? "USER" : userId[..Math.Min(6, userId.Length)]);

            return $"COC {tro.MaPhong} {maNguoiGui}".Trim();
        }

        private string TaoLinkQrTienCoc(CaiDatThanhToan caiDat, Tro tro, decimal tienCoc, string? userId, string? soDienThoai = null)
        {
            var bank = UrlEncoder.Default.Encode(caiDat.MaNganHang.Trim());
            var account = UrlEncoder.Default.Encode(caiDat.SoTaiKhoan.Trim());
            var accountName = UrlEncoder.Default.Encode(caiDat.TenChuTaiKhoan.Trim());
            var addInfo = UrlEncoder.Default.Encode(TaoNoiDungChuyenKhoanCoc(tro, userId, soDienThoai));
            var amount = ((long)tienCoc).ToString();

            return $"https://img.vietqr.io/image/{bank}-{account}-compact2.png?amount={amount}&addInfo={addInfo}&accountName={accountName}";
        }

        private async Task NapThongTinQrCocAsync(Tro tro, decimal tienCoc, string? userId, string? soDienThoai = null)
        {
            var caiDat = await GetCaiDatThanhToanAsync();
            ViewBag.CaiDatThanhToanCoc = caiDat;
            ViewBag.NoiDungChuyenKhoanCoc = TaoNoiDungChuyenKhoanCoc(tro, userId, soDienThoai);

            if (caiDat != null && tienCoc > 0)
            {
                ViewBag.QrTienCoc = TaoLinkQrTienCoc(caiDat, tro, tienCoc, userId, soDienThoai);
            }
        }

        // =========================================================
        // 1. TẠO PHÒNG TRỌ - GET
        // =========================================================
        [HttpGet]
        [Authorize]
        public async Task<IActionResult> Create()
        {
            var model = new CreateTroViewModel
            {
                TieuDe = "",
                MaPhong = "",
                MoTa = "",
                Gia = 0,
                TienCoc = 0,
                DienTich = 0,
                TrangThai = TrangThaiPhong.DangTrong,
                MainImageIndex = 0,
                Categories = await _context.Categories
                    .Where(c => c.TrangThai == true)
                    .OrderBy(c => c.TenDanhMuc)
                    .ToListAsync(),
                DichVus = await _context.DichVus
                    .Where(d => d.TrangThai == true)
                    .OrderBy(d => d.TenDichVu)
                    .ToListAsync()
            };
            return View("CreateRoom", model);
        }

        // =========================================================
        // 2. TẠO PHÒNG TRỌ - POST
        // =========================================================
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize]
        public async Task<IActionResult> Create(IFormCollection form)
        {
            try
            {
                var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);

                if (string.IsNullOrEmpty(userId))
                {
                    TempData["Error"] = "Bạn chưa đăng nhập hoặc phiên đăng nhập đã hết hạn.";
                    return RedirectToAction("Login", "Account");
                }

                var user = await _userManager.FindByIdAsync(userId);

                if (user == null)
                {
                    TempData["Error"] = "Không tìm thấy tài khoản người dùng.";
                    return RedirectToAction("Create");
                }

                var tieuDe = form["TieuDe"].ToString();
                var maPhong = form["MaPhong"].ToString();
                var moTa = form["MoTa"].ToString();

                decimal.TryParse(form["Gia"], out var gia);
                decimal.TryParse(form["TienCoc"], out var tienCoc);
                double.TryParse(form["DienTich"], out var dienTich);
                int.TryParse(form["CategoryId"], out var categoryId);
                int.TryParse(form["TrangThai"], out var trangThaiInt);
                int.TryParse(form["MainImageIndex"], out var mainImageIndex);

                if (string.IsNullOrWhiteSpace(tieuDe))
                {
                    TempData["Error"] = "Tên phòng không được để trống.";
                    return RedirectToAction("Create");
                }

                if (string.IsNullOrWhiteSpace(maPhong))
                {
                    TempData["Error"] = "Mã phòng không được để trống.";
                    return RedirectToAction("Create");
                }

                var tro = new Tro
                {
                    TieuDe = tieuDe.Trim(),
                    MaPhong = maPhong.Trim(),
                    MoTa = moTa ?? "",
                    Gia = gia,
                    TienCoc = tienCoc,
                    DienTich = dienTich,
                    TrangThai = (TrangThaiPhong)trangThaiInt,
                    CategoryId = categoryId == 0 ? null : categoryId,
                    UserId = userId,
                    NgayDang = DateTime.Now,
                    IsDeleted = false,
                    ViewCount = 0
                };

                _context.Tros.Add(tro);
                await _context.SaveChangesAsync();

                // Lưu dịch vụ
                var selectedDichVuIds = form["SelectedDichVuIds"];

                if (selectedDichVuIds.Count > 0)
                {
                    foreach (var value in selectedDichVuIds)
                    {
                        if (int.TryParse(value, out var dichVuId))
                        {
                            _context.TroDichVus.Add(new TroDichVu
                            {
                                TroId = tro.Id,
                                DichVuId = dichVuId
                            });
                        }
                    }

                    await _context.SaveChangesAsync();
                }

                // Lưu ảnh
                var files = Request.Form.Files;

                if (files != null && files.Count > 0)
                {
                    var uploadFolder = Path.Combine(
                        Directory.GetCurrentDirectory(),
                        "wwwroot",
                        "images",
                        "rooms"
                    );

                    if (!Directory.Exists(uploadFolder))
                    {
                        Directory.CreateDirectory(uploadFolder);
                    }

                    var allowedExtensions = new[] { ".jpg", ".jpeg", ".png", ".webp" };

                    for (int i = 0; i < files.Count; i++)
                    {
                        var file = files[i];

                        if (file == null || file.Length <= 0)
                            continue;

                        var extension = Path.GetExtension(file.FileName).ToLower();

                        if (!allowedExtensions.Contains(extension))
                            continue;

                        var fileName = Guid.NewGuid().ToString() + extension;
                        var filePath = Path.Combine(uploadFolder, fileName);

                        using (var stream = new FileStream(filePath, FileMode.Create))
                        {
                            await file.CopyToAsync(stream);
                        }

                        _context.AnhPhongs.Add(new AnhPhong
                        {
                            TroId = tro.Id,
                            Url = "rooms/" + fileName,
                            IsMain = i == mainImageIndex
                        });
                    }

                    await _context.SaveChangesAsync();
                }

                TempData["Success"] = "Thêm phòng trọ thành công!";
                return RedirectToAction("Dashboard", "Admin", new { section = "rooms" });
            }
            catch (Exception ex)
            {
                TempData["Error"] = "Lỗi khi lưu phòng: " + ex.Message;

                if (ex.InnerException != null)
                {
                    TempData["Error"] += " | Chi tiết: " + ex.InnerException.Message;
                }

                return RedirectToAction("Create");
            }
        }

  
        // =========================================================
        // 3. DANH SÁCH QUẢN LÝ PHÒNG
        // =========================================================
        [HttpGet]
        [Authorize(Roles = "Admin")]
        public IActionResult Manage()
        {
            return RedirectToAction("Dashboard", "Admin", new
            {
                section = "rooms"
            });
        }

        // =========================================================
        // 4. CHI TIẾT PHÒNG
        // =========================================================
        [AllowAnonymous]
        public async Task<IActionResult> Details(int id)
        {
            var room = await _context.Tros
                .Include(t => t.User)
                .Include(t => t.Category)
                .Include(t => t.AnhPhongs)
                .Include(t => t.TroDichVus)
                    .ThenInclude(tdv => tdv.DichVu)
                .Include(t => t.Reviews)
                    .ThenInclude(r => r.User)
                .FirstOrDefaultAsync(t => t.Id == id);

            if (room == null)
            {
                return RedirectToAction("Index", "Home");
            }

            ViewBag.IsAdmin = User.IsInRole("Admin");
            ViewBag.IsOwner = User.FindFirstValue(ClaimTypes.NameIdentifier) == room.UserId;
            ViewBag.CanEdit = ViewBag.IsAdmin || ViewBag.IsOwner;

            bool isFavorited = false;
            if (User.Identity?.IsAuthenticated == true)
            {
                var currentUserId = User.FindFirstValue(ClaimTypes.NameIdentifier);
                isFavorited = await _context.Favorites
                    .AnyAsync(f => f.TroId == id && f.UserId == currentUserId);
            }
            ViewBag.IsFavorited = isFavorited;

            return View(room);
        }

        // =========================================================
        // 5. YÊU THÍCH PHÒNG
        // =========================================================
        [HttpPost]
        [Authorize]
        public async Task<IActionResult> ToggleFavorite(int troId)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            var favorite = await _context.Favorites
                .FirstOrDefaultAsync(f => f.TroId == troId && f.UserId == userId);

            if (favorite != null)
            {
                _context.Favorites.Remove(favorite);
                await _context.SaveChangesAsync();
                return Json(new { success = true, isFavorited = false });
            }

            _context.Favorites.Add(new Favorite
            {
                TroId = troId,
                UserId = userId
            });
            await _context.SaveChangesAsync();
            return Json(new { success = true, isFavorited = true });
        }

        // =========================================================
        // 6. SỬA PHÒNG - GET
        // =========================================================
        [HttpGet]
        [Authorize]
        public async Task<IActionResult> Edit(int id)
        {
            var tro = await _context.Tros
                .Include(t => t.TroDichVus)
                .Include(t => t.AnhPhongs)
                .FirstOrDefaultAsync(t => t.Id == id);

            if (tro == null)
            {
                return NotFound();
            }

            var currentUserId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (tro.UserId != currentUserId && !User.IsInRole("Admin"))
            {
                TempData["Error"] = "Bạn không có quyền chỉnh sửa phòng này!";
                return RedirectToAction("Index", "Home");
            }

            var categories = await _context.Categories
                .Where(c => c.TrangThai == true)
                .OrderBy(c => c.TenDanhMuc)
                .ToListAsync();

            var dichVus = await _context.DichVus
                .Where(d => d.TrangThai == true)
                .OrderBy(d => d.TenDichVu)
                .ToListAsync();

            var model = new EditTroViewModel
            {
                Id = tro.Id,
                TieuDe = tro.TieuDe,
                MaPhong = tro.MaPhong,
                Gia = tro.Gia,
                TienCoc = tro.TienCoc,
                MoTa = tro.MoTa,
                DienTich = tro.DienTich,
                TrangThai = tro.TrangThai,
                CategoryId = tro.CategoryId,
                Categories = categories,
                DichVus = dichVus,
                SelectedDichVuIds = tro.TroDichVus.Select(x => x.DichVuId).ToList()
            };

            return View("EditRoom", model);
        }

        // =========================================================
        // 7. SỬA PHÒNG - POST
        // =========================================================
        [HttpPost]
        [Authorize]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(EditTroViewModel model)
        {
            async Task ReloadEditData()
            {
                model.Categories = await _context.Categories
                    .Where(c => c.TrangThai == true)
                    .OrderBy(c => c.TenDanhMuc)
                    .ToListAsync();
                model.DichVus = await _context.DichVus
                    .Where(d => d.TrangThai == true)
                    .OrderBy(d => d.TenDichVu)
                    .ToListAsync();
            }

            try
            {
                if (!ModelState.IsValid)
                {
                    await ReloadEditData();
                    TempData["Error"] = "Dữ liệu chưa hợp lệ. Vui lòng kiểm tra lại.";
                    return View("EditRoom", model);
                }

                var tro = await _context.Tros
                    .Include(t => t.TroDichVus)
                    .FirstOrDefaultAsync(t => t.Id == model.Id);

                if (tro == null)
                {
                    return NotFound();
                }

                var currentUserId = User.FindFirstValue(ClaimTypes.NameIdentifier);
                if (tro.UserId != currentUserId && !User.IsInRole("Admin"))
                {
                    return Forbid();
                }

                tro.TieuDe = model.TieuDe?.Trim() ?? "";
                tro.MaPhong = model.MaPhong?.Trim() ?? "";
                tro.Gia = model.Gia;
                tro.TienCoc = model.TienCoc;
                tro.MoTa = model.MoTa ?? "";
                tro.DienTich = model.DienTich;
                tro.TrangThai = model.TrangThai;
                tro.CategoryId = model.CategoryId;

                // Xóa dịch vụ cũ
                var oldServices = await _context.TroDichVus
                    .Where(x => x.TroId == tro.Id)
                    .ToListAsync();
                _context.TroDichVus.RemoveRange(oldServices);

                // Thêm dịch vụ mới
                if (model.SelectedDichVuIds != null && model.SelectedDichVuIds.Any())
                {
                    foreach (var dichVuId in model.SelectedDichVuIds.Distinct())
                    {
                        _context.TroDichVus.Add(new TroDichVu
                        {
                            TroId = tro.Id,
                            DichVuId = dichVuId
                        });
                    }
                }

                await _context.SaveChangesAsync();

                TempData["Success"] = "Cập nhật phòng trọ thành công!";
                return RedirectToAction("Dashboard", "Admin", new { section = "rooms" });
            }
            catch (Exception ex)
            {
                await ReloadEditData();
                TempData["Error"] = "Lỗi hệ thống: " + ex.Message;
                if (ex.InnerException != null)
                {
                    TempData["Error"] += " | Chi tiết: " + ex.InnerException.Message;
                }
                return View("EditRoom", model);
            }
        }

        // =========================================================
        // 8. XÓA PHÒNG - GET
        // =========================================================
        [Authorize]
        public async Task<IActionResult> Delete(int id)
        {
            var tro = await _context.Tros
                .Include(t => t.AnhPhongs)
                .FirstOrDefaultAsync(t => t.Id == id);

            if (tro == null)
            {
                return NotFound();
            }

            var currentUserId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (tro.UserId != currentUserId && !User.IsInRole("Admin"))
            {
                TempData["Error"] = "Bạn không có quyền xóa phòng này!";
                return RedirectToAction("Index", "Home");
            }

            return View(tro);
        }

        // =========================================================
        // 9. XÓA PHÒNG - POST
        // =========================================================
        [HttpPost, ActionName("Delete")]
        [Authorize]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            var tro = await _context.Tros
                .Include(t => t.AnhPhongs)
                .Include(t => t.TroDichVus)
                .FirstOrDefaultAsync(t => t.Id == id);

            if (tro == null)
            {
                return NotFound();
            }

            var currentUserId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (tro.UserId != currentUserId && !User.IsInRole("Admin"))
            {
                TempData["Error"] = "Bạn không có quyền xóa phòng này!";
                return RedirectToAction("Index", "Home");
            }

            try
            {
                // Không xóa thật để tránh lỗi khóa ngoại và giữ lịch sử hợp đồng/hóa đơn.
                // Khi bấm xóa, hệ thống chỉ chuyển phòng sang trạng thái ngừng sử dụng/ẩn.
                tro.IsDeleted = true;
                await _context.SaveChangesAsync();
                TempData["Success"] = "Đã chuyển phòng sang trạng thái ngừng sử dụng.";

                return RedirectToAction("Dashboard", "Admin", new { section = "rooms" });
            }
            catch (Exception ex)
            {
                TempData["Error"] = "Lỗi khi xóa phòng: " + ex.Message;
                return RedirectToAction("Dashboard", "Admin", new { section = "rooms" });
            }
        }

        // =========================================================
        // 10. YÊU CẦU THUÊ PHÒNG / LIÊN HỆ THÊM
        // =========================================================
        [HttpGet]
        [Authorize]
        public async Task<IActionResult> ThuePhong(int id)
        {
            var tro = await _context.Tros.FirstOrDefaultAsync(t => t.Id == id && !t.IsDeleted);
            if (tro == null) return NotFound();

            if (tro.TrangThai != TrangThaiPhong.DangTrong)
            {
                TempData["Error"] = "Phòng này hiện không còn trống để gửi yêu cầu thuê.";
                return RedirectToAction("Details", new { id });
            }

            var user = await _userManager.GetUserAsync(User);
            var tienCoc = tro.TienCoc > 0 ? tro.TienCoc : tro.Gia * 0.2m;
            var model = new ThuePhongViewModel
            {
                TroId = tro.Id,
                MaPhong = tro.MaPhong,
                TieuDe = tro.TieuDe,
                Gia = tro.Gia,
                TienCoc = tienCoc,
                HoTen = user?.FullName ?? string.Empty,
                Email = user?.Email ?? string.Empty,
                SoDienThoai = user?.PhoneNumber ?? string.Empty,
                DiaChi = user?.Address ?? string.Empty,
                NgayNhan = DateTime.Today.AddDays(1)
            };

            await NapThongTinQrCocAsync(tro, tienCoc, user?.Id, model.SoDienThoai);

            return View(model);
        }

        [HttpPost]
        [Authorize]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ThuePhong(ThuePhongViewModel model)
        {
            var tro = await _context.Tros.FirstOrDefaultAsync(t => t.Id == model.TroId && !t.IsDeleted);
            if (tro == null) return NotFound();

            model.MaPhong = tro.MaPhong;
            model.TieuDe = tro.TieuDe;
            model.Gia = tro.Gia;
            model.TienCoc = tro.TienCoc > 0 ? tro.TienCoc : tro.Gia * 0.2m;

            if (tro.TrangThai != TrangThaiPhong.DangTrong)
            {
                ModelState.AddModelError("", "Phòng này hiện không còn trống để gửi yêu cầu thuê.");
            }

            if (!model.DaChuyenKhoanTienCoc)
            {
                ModelState.AddModelError(nameof(model.DaChuyenKhoanTienCoc), "Vui lòng chuyển khoản tiền cọc và tick xác nhận trước khi gửi yêu cầu.");
            }

            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);

            if (!ModelState.IsValid)
            {
                await NapThongTinQrCocAsync(tro, model.TienCoc, userId, model.SoDienThoai);
                return View(model);
            }

            var daGui = await _context.Bookings.AnyAsync(b =>
                b.UserId == userId &&
                b.TroId == model.TroId &&
                (b.TrangThai == "ChoDuyet" || b.TrangThai == "ChoThanhToan" || b.TrangThai == "ChoXacNhan"));

            if (daGui)
            {
                TempData["Error"] = "Bạn đã gửi yêu cầu thuê phòng này rồi. Vui lòng chờ Admin xử lý.";
                return RedirectToAction("YeuCauCuaToi");
            }

            var booking = new Booking
            {
                TroId = model.TroId,
                UserId = userId ?? string.Empty,
                NgayDat = DateTime.Now,
                NgayNhan = model.NgayNhan,
                TienCoc = model.TienCoc,
                TrangThai = "ChoDuyet", // Đã gửi xác nhận chuyển cọc, chờ Admin kiểm tra ngân hàng và duyệt
                HoTen = model.HoTen.Trim(),
                Email = model.Email.Trim(),
                SoDienThoai = model.SoDienThoai.Trim(),
                SoCCCD = model.SoCCCD.Trim(),
                DiaChi = model.DiaChi.Trim(),
                GhiChu = model.GhiChu
            };

            _context.Bookings.Add(booking);
            tro.TrangThai = TrangThaiPhong.DangXuLy;

            await ThemThongBaoAdminAsync(
                $"Có yêu cầu thuê phòng {tro.MaPhong} từ {booking.HoTen}.",
                "/Admin/Dashboard?section=bookings");

            await _context.SaveChangesAsync();

            TempData["Success"] = "Đã gửi yêu cầu thuê phòng thành công. Admin sẽ kiểm tra tiền cọc và duyệt yêu cầu.";
            return RedirectToAction("YeuCauCuaToi");
        }

        [HttpGet]
        [Authorize]
        public async Task<IActionResult> LienHePhong(int id)
        {
            var tro = await _context.Tros.FirstOrDefaultAsync(t => t.Id == id && !t.IsDeleted);
            if (tro == null) return NotFound();

            var user = await _userManager.GetUserAsync(User);
            var model = new YeuCauLienHeViewModel
            {
                TroId = tro.Id,
                MaPhong = tro.MaPhong,
                TieuDe = tro.TieuDe,
                Gia = tro.Gia,
                HoTen = user?.FullName ?? string.Empty,
                Email = user?.Email ?? string.Empty,
                SoDienThoai = user?.PhoneNumber ?? string.Empty,
                NoiDung = $"Tôi muốn được tư vấn thêm về phòng {tro.MaPhong}."
            };

            return View(model);
        }

        [HttpPost]
        [Authorize]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> LienHePhong(YeuCauLienHeViewModel model)
        {
            var tro = await _context.Tros.FirstOrDefaultAsync(t => t.Id == model.TroId && !t.IsDeleted);
            if (tro == null) return NotFound();

            model.MaPhong = tro.MaPhong;
            model.TieuDe = tro.TieuDe;
            model.Gia = tro.Gia;

            if (!ModelState.IsValid) return View(model);

            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            var yeuCau = new YeuCauLienHe
            {
                UserId = userId ?? string.Empty,
                TroId = model.TroId,
                HoTen = model.HoTen.Trim(),
                Email = model.Email.Trim(),
                SoDienThoai = model.SoDienThoai.Trim(),
                NoiDung = model.NoiDung.Trim(),
                TrangThai = "Moi",
                NgayGui = DateTime.Now
            };

            _context.YeuCauLienHes.Add(yeuCau);

            await ThemThongBaoAdminAsync(
                $"Có yêu cầu liên hệ về phòng {tro.MaPhong} từ {yeuCau.HoTen}.",
                "/Admin/Dashboard?section=contacts");

            await _context.SaveChangesAsync();

            TempData["Success"] = "Đã gửi yêu cầu liên hệ. Admin sẽ phản hồi lại bạn sớm nhất.";
            return RedirectToAction("Details", new { id = model.TroId });
        }

        [Authorize]
        public async Task<IActionResult> YeuCauCuaToi()
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);

            var bookings = await _context.Bookings
                .Include(b => b.Tro)
                .Where(b => b.UserId == userId)
                .OrderByDescending(b => b.NgayDat)
                .ToListAsync();

            return View(bookings);
        }

        private async Task ThemThongBaoAdminAsync(string message, string url)
        {
            var adminUsers = await _userManager.GetUsersInRoleAsync("Admin");
            foreach (var admin in adminUsers)
            {
                _context.Notifications.Add(new Notification
                {
                    UserId = admin.Id,
                    CreatedAt = DateTime.Now,
                    IsRead = false,
                    Message = message,
                    Url = url
                });
            }
        }
    }
}