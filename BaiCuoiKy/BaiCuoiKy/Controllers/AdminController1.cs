using BaiCuoiKy.Models;
using BaiCuoiKy.Models.ViewModel;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

// admin@gmail.com
// Admin@123

namespace BaiCuoiKy.Controllers
{
    [Authorize(Roles = "Admin")]
    public class AdminController : Controller
    {
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly RoleManager<IdentityRole> _roleManager;
        private readonly AppDbContext _context;
        private readonly SignInManager<ApplicationUser> _signInManager;
        private readonly ILogger<AdminController> _logger;

        public AdminController(
            UserManager<ApplicationUser> userManager,
            RoleManager<IdentityRole> roleManager,
            AppDbContext context,
            SignInManager<ApplicationUser> signInManager,
            ILogger<AdminController> logger)
        {
            _userManager = userManager;
            _roleManager = roleManager;
            _context = context;
            _signInManager = signInManager;
            _logger = logger;
        }

        public IActionResult ManageSystem()
        {
            return RedirectToAction("Dashboard", new { section = "overview" });
        }

        // =====================================================
        // DTO: NHẬN REQUEST CẬP NHẬT TRẠNG THÁI PHÒNG
        // =====================================================
        public class UpdateTrangThaiDto
        {
            public int Id { get; set; }
            public int TrangThai { get; set; }
        }

        // =====================================================
        // HELPER: CHẶN ĐỔI TRẠNG THÁI PHÒNG SAI LUỒNG
        // =====================================================
        private async Task<string?> KiemTraDoiTrangThaiPhongAsync(int troId, TrangThaiPhong trangThaiMoi)
        {
            var coKhachDangThue = await _context.KhachThues
                .AnyAsync(k => k.TroId == troId && k.TrangThai == "DangThue");

            var coHopDongHieuLuc = await _context.HopDongs
                .AnyAsync(h => h.TroId == troId && h.TrangThai == "DangHieuLuc");

            var coYeuCauDangChoDuyet = await _context.Bookings
                .AnyAsync(b => b.TroId == troId && b.TrangThai == "ChoDuyet");

            var phongDangCoNguoiO = coKhachDangThue || coHopDongHieuLuc;

            if (phongDangCoNguoiO && trangThaiMoi != TrangThaiPhong.DaChoThue)
            {
                return "Phòng đang có khách thuê hoặc hợp đồng hiệu lực. Không thể đổi sang trạng thái khác. Vui lòng dùng chức năng Trả phòng/Kết thúc hợp đồng.";
            }

            if (trangThaiMoi == TrangThaiPhong.DaChoThue && !phongDangCoNguoiO)
            {
                return "Phòng chưa có khách thuê/hợp đồng hiệu lực. Không nên đổi trực tiếp sang Đã cho thuê. Vui lòng duyệt yêu cầu thuê hoặc thêm khách thuê để hệ thống tạo hợp đồng đúng luồng.";
            }

            if (trangThaiMoi == TrangThaiPhong.DangTrong && coYeuCauDangChoDuyet)
            {
                return "Phòng đang có yêu cầu thuê chờ duyệt. Vui lòng duyệt hoặc từ chối yêu cầu trước khi chuyển về Đang trống.";
            }

            return null;
        }

        // =====================================================
        // API: CẬP NHẬT TRẠNG THÁI PHÒNG
        // =====================================================
        [HttpPost]
        public async Task<IActionResult> UpdateTrangThai([FromBody] UpdateTrangThaiDto model)
        {
            var tro = await _context.Tros.FirstOrDefaultAsync(t => t.Id == model.Id);
            if (tro == null)
            {
                return Json(new { success = false, message = "Không tìm thấy phòng trọ." });
            }

            var trangThaiMoi = (TrangThaiPhong)model.TrangThai;
            var loi = await KiemTraDoiTrangThaiPhongAsync(tro.Id, trangThaiMoi);
            if (!string.IsNullOrEmpty(loi))
            {
                return Json(new { success = false, message = loi });
            }

            tro.TrangThai = trangThaiMoi;
            await _context.SaveChangesAsync();

            return Json(new { success = true, message = "Cập nhật trạng thái phòng thành công." });
        }

        // =====================================================
        // HELPER: LẤY CHỮ CÁI ĐẦU TÊN USER
        // =====================================================
        private string GetInitials(string name)
        {
            if (string.IsNullOrEmpty(name))
            {
                return "A";
            }

            var parts = name.Trim().Split(' ');
            if (parts.Length >= 2)
            {
                return parts[0][0].ToString().ToUpper() + parts[1][0].ToString().ToUpper();
            }

            return name[0].ToString().ToUpper();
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


        // =====================================================
        // DANH SÁCH USER + SEARCH + FILTER + SORT
        // =====================================================
        public async Task<IActionResult> Index(string sortOrder, string searchString, string roleFilter)
        {
            ViewBag.CurrentSort = sortOrder;
            ViewBag.CurrentSearch = searchString;
            ViewBag.CurrentRoleFilter = roleFilter;

            var usersQuery = _userManager.Users.AsQueryable();

            if (!string.IsNullOrEmpty(searchString))
            {
                usersQuery = usersQuery.Where(u =>
                    u.UserName.Contains(searchString) ||
                    u.Email.Contains(searchString) ||
                    u.FullName.Contains(searchString));
            }

            var users = await usersQuery.ToListAsync();
            var userList = new List<ManagerUsersViewModel>();

            foreach (var user in users)
            {
                var roles = await _userManager.GetRolesAsync(user);
                var isLocked = await _userManager.IsLockedOutAsync(user);

                userList.Add(new ManagerUsersViewModel
                {
                    User = user,
                    Roles = roles.ToList(),
                    TotalTros = await _context.Tros.CountAsync(t => t.UserId == user.Id),
                    TotalBookings = await _context.Bookings.CountAsync(b => b.UserId == user.Id),
                    IsLocked = isLocked
                });
            }

            if (!string.IsNullOrEmpty(roleFilter) && roleFilter != "All")
            {
                userList = userList.Where(u => u.Roles.Contains(roleFilter)).ToList();
            }

            userList = sortOrder switch
            {
                "name_desc" => userList.OrderByDescending(u => u.User.UserName).ToList(),
                "email" => userList.OrderBy(u => u.User.Email).ToList(),
                "email_desc" => userList.OrderByDescending(u => u.User.Email).ToList(),
                "fullname" => userList.OrderBy(u => u.User.FullName).ToList(),
                "fullname_desc" => userList.OrderByDescending(u => u.User.FullName).ToList(),
                _ => userList.OrderBy(u => u.User.UserName).ToList()
            };

            var rolesList = await _roleManager.Roles.Select(r => r.Name).ToListAsync();
            rolesList.Insert(0, "All");
            ViewBag.RolesList = rolesList;
            ViewBag.Users = userList;

            return View("Users", userList);
        }
        [HttpGet]
        public async Task<IActionResult> KhachThues(string searchKeyword, string status)
        {
            ViewBag.ActiveSection = "tenants";
            var query = _context.KhachThues
                .Include(k => k.User)
                .Include(k => k.Tro)
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(searchKeyword))
            {
                var keyword = searchKeyword.ToLower();

                query = query.Where(k =>
                    k.HoTen.ToLower().Contains(keyword) ||
                    k.SoCCCD.Contains(keyword) ||
                    k.SoDienThoai.Contains(keyword) ||
                    k.Email.ToLower().Contains(keyword) ||
                    k.MaKhachThue.ToLower().Contains(keyword));
            }

            if (!string.IsNullOrWhiteSpace(status) && status != "All")
            {
                query = query.Where(k => k.TrangThai == status);
            }

            var khachThues = await query
                .OrderByDescending(k => k.Id)
                .ToListAsync();

            ViewBag.SearchKeyword = searchKeyword;
            ViewBag.Status = status;

            return View("KhachThues", khachThues);
        }

        // =====================================================
        // GET: FORM SỬA USER
        // =====================================================
        [HttpGet]
        public async Task<IActionResult> EditUser(string id)
        {
            var user = await _userManager.FindByIdAsync(id);
            if (user == null)
            {
                return NotFound();
            }

            var userRoles = await _userManager.GetRolesAsync(user);
            var allRoles = await _roleManager.Roles.Select(r => r.Name).ToListAsync();

            return View(new EditUserViewModel
            {
                Id = user.Id,
                UserName = user.UserName,
                Email = user.Email,
                FullName = user.FullName,
                Address = user.Address,
                PhoneNumber = user.PhoneNumber,
                IsLocked = await _userManager.IsLockedOutAsync(user),
                Roles = allRoles,
                UserRoles = userRoles.ToList()
            });
        }

        // =====================================================
        // POST: CẬP NHẬT USER + ROLE + LOCK
        // =====================================================
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(EditUserViewModel model)
        {
            if (!ModelState.IsValid)
            {
                return View("EditUser", model);
            }

            var user = await _userManager.FindByIdAsync(model.Id);
            if (user == null)
            {
                return NotFound();
            }

            user.FullName = model.FullName;
            user.Address = model.Address;
            user.PhoneNumber = model.PhoneNumber;
            user.Email = model.Email;
            user.UserName = model.UserName;

            var result = await _userManager.UpdateAsync(user);
            if (!result.Succeeded)
            {
                return View("EditUser", model);
            }

            if (model.IsLocked)
            {
                await _userManager.SetLockoutEndDateAsync(user, DateTimeOffset.MaxValue);
            }
            else
            {
                await _userManager.SetLockoutEndDateAsync(user, null);
            }

            var currentRoles = await _userManager.GetRolesAsync(user);
            var selectedRoles = model.SelectedRoles ?? new List<string>();

            var rolesToAdd = selectedRoles.Except(currentRoles).ToList();
            var rolesToRemove = currentRoles.Except(selectedRoles).ToList();

            if (rolesToAdd.Any())
            {
                await _userManager.AddToRolesAsync(user, rolesToAdd);
            }

            if (rolesToRemove.Any())
            {
                await _userManager.RemoveFromRolesAsync(user, rolesToRemove);
            }

            var currentUserId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (user.Id == currentUserId)
            {
                await _signInManager.RefreshSignInAsync(user);
            }

            TempData["Success"] = "Cập nhật thành công!";

            if (selectedRoles.Contains("Admin"))
            {
                return RedirectToAction("ManageSystem", "Admin");
            }

            return RedirectToAction("Index", "Home");
        }

        // =====================================================
        // KHÓA USER
        // =====================================================
        [HttpPost]
        public async Task<IActionResult> LockUser(string id)
        {
            var user = await _userManager.FindByIdAsync(id);

            if (user != null)
            {
                await _userManager.SetLockoutEndDateAsync(user, DateTimeOffset.MaxValue);
            }

            return RedirectToAction("Dashboard", new { section = "users" });
        }

        // =====================================================
        // MỞ KHÓA USER
        // =====================================================
        [HttpPost]
        public async Task<IActionResult> UnlockUser(string id)
        {
            var user = await _userManager.FindByIdAsync(id);

            if (user != null)
            {
                await _userManager.SetLockoutEndDateAsync(user, null);
            }

            return RedirectToAction("Dashboard", new { section = "users" });
        }

        // =====================================================
        // XÓA USER
        // =====================================================
        [HttpPost]
        public async Task<IActionResult> Delete(string id)
        {
            var user = await _userManager.FindByIdAsync(id);

            if (user != null)
            {
                await _userManager.DeleteAsync(user);
            }

            return RedirectToAction("Dashboard", new { section = "users" });
        }

        // =====================================================
        // CÀI ĐẶT THÔNG TIN NHÀ TRỌ
        // =====================================================
        [HttpGet]
        public async Task<IActionResult> ThongTinNhaTro()
        {
            ViewBag.ActiveSection = "settings";

            var model = await _context.ThongTinNhaTros
                .FirstOrDefaultAsync(t => t.DangSuDung);

            if (model == null)
            {
                model = new ThongTinNhaTro
                {
                    TenNhaTro = "House88",
                    TenChuTro = "Chủ nhà trọ",
                    SoDienThoai = "",
                    Email = "",
                    DiaChi = "",
                    GhiChuHoaDon = "Vui lòng thanh toán đúng hạn và giữ lại biên lai chuyển khoản.",
                    DangSuDung = true,
                    NgayCapNhat = DateTime.Now
                };
            }

            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ThongTinNhaTro(ThongTinNhaTro model)
        {
            ViewBag.ActiveSection = "settings";

            if (!ModelState.IsValid)
            {
                return View(model);
            }

            var current = await _context.ThongTinNhaTros
                .FirstOrDefaultAsync(t => t.DangSuDung);

            if (current == null)
            {
                model.DangSuDung = true;
                model.NgayCapNhat = DateTime.Now;
                _context.ThongTinNhaTros.Add(model);
            }
            else
            {
                current.TenNhaTro = model.TenNhaTro;
                current.TenChuTro = model.TenChuTro;
                current.SoDienThoai = model.SoDienThoai;
                current.Email = model.Email;
                current.DiaChi = model.DiaChi;
                current.GhiChuHoaDon = model.GhiChuHoaDon;
                current.DangSuDung = true;
                current.NgayCapNhat = DateTime.Now;
            }

            await _context.SaveChangesAsync();

            TempData["Success"] = "Đã lưu thông tin nhà trọ.";
            return RedirectToAction(nameof(ThongTinNhaTro));
        }

        // =====================================================
        // DASHBOARD ADMIN
        // =====================================================
        public async Task<IActionResult> Dashboard(
            string section = "overview",
            string searchKeyword = null,
            int? status = null,
            int? categoryId = null,
            decimal? minPrice = null,
            decimal? maxPrice = null,
            string searchName = null,
            string searchEmail = null,
            string searchPhone = null,
            int? lockStatus = null,
            string dashboardKieuKy = null,
            int? dashboardThang = null,
            int? dashboardNam = null,
            int? dashboardTroId = null,
            string dashboardBieuDo = null)
        {
            ViewBag.ActiveSection = section;

            switch (section)
            {
                case "bookings":
                    var allBookings = await _context.Bookings
                        .Include(b => b.User)
                        .Include(b => b.Tro)
                        .OrderByDescending(b => b.NgayDat)
                        .ToListAsync();

                    ViewBag.Bookings = allBookings;
                    return View(new DashboardViewModel { ActiveSection = section });

                case "contacts":
                    var allContacts = await _context.YeuCauLienHes
                        .Include(y => y.User)
                        .Include(y => y.Tro)
                        .OrderByDescending(y => y.NgayGui)
                        .ToListAsync();

                    ViewBag.YeuCauLienHes = allContacts;
                    return View(new DashboardViewModel { ActiveSection = section });

                case "rooms":
                    ViewBag.Categories = await _context.Categories
                        .Where(c => c.TrangThai == true)
                        .ToListAsync();

                    var roomQuery = _context.Tros
                        .Include(t => t.User)
                        .Include(t => t.AnhPhongs)
                        .Include(t => t.Category)
                        .AsQueryable();

                    if (!string.IsNullOrEmpty(searchKeyword))
                    {
                        var keyword = searchKeyword.ToLower();

                        roomQuery = roomQuery.Where(t =>
                            t.TieuDe.ToLower().Contains(keyword) ||
                            t.MaPhong.ToLower().Contains(keyword));
                    }

                    if (categoryId.HasValue)
                    {
                        roomQuery = roomQuery.Where(t => t.CategoryId == categoryId.Value);
                    }

                    if (status.HasValue)
                    {
                        roomQuery = roomQuery.Where(t => (int)t.TrangThai == status.Value);
                    }

                    if (minPrice.HasValue)
                    {
                        roomQuery = roomQuery.Where(t => t.Gia >= minPrice.Value);
                    }

                    if (maxPrice.HasValue)
                    {
                        roomQuery = roomQuery.Where(t => t.Gia <= maxPrice.Value);
                    }

                    ViewBag.Rooms = await roomQuery
                        .OrderByDescending(t => t.NgayDang)
                        .ToListAsync();

                    ViewBag.SearchKeyword = searchKeyword;
                    ViewBag.Status = status;
                    ViewBag.CategoryId = categoryId;
                    ViewBag.MinPrice = minPrice;
                    ViewBag.MaxPrice = maxPrice;

                    return View("_Rooms");

                case "users":
                    var userQuery = _userManager.Users.AsQueryable();

                    if (!string.IsNullOrEmpty(searchName))
                    {
                        var keywordName = searchName.ToLower();

                        userQuery = userQuery.Where(u =>
                            (u.FullName != null && u.FullName.ToLower().Contains(keywordName)) ||
                            (u.UserName != null && u.UserName.ToLower().Contains(keywordName)));
                    }

                    if (!string.IsNullOrEmpty(searchEmail))
                    {
                        var keywordEmail = searchEmail.ToLower();

                        userQuery = userQuery.Where(u =>
                            u.Email != null && u.Email.ToLower().Contains(keywordEmail));
                    }

                    if (!string.IsNullOrEmpty(searchPhone))
                    {
                        userQuery = userQuery.Where(u =>
                            u.PhoneNumber != null && u.PhoneNumber.Contains(searchPhone));
                    }

                    if (lockStatus.HasValue)
                    {
                        if (lockStatus == 1)
                        {
                            userQuery = userQuery.Where(u =>
                                u.LockoutEnd == null || u.LockoutEnd <= DateTimeOffset.UtcNow);
                        }
                        else if (lockStatus == 2)
                        {
                            userQuery = userQuery.Where(u =>
                                u.LockoutEnd != null && u.LockoutEnd > DateTimeOffset.UtcNow);
                        }
                    }

                    var users = await userQuery.ToListAsync();
                    var userList = new List<ManagerUsersViewModel>();

                    foreach (var u in users)
                    {
                        var roles = await _userManager.GetRolesAsync(u);
                        var isLocked = await _userManager.IsLockedOutAsync(u);

                        userList.Add(new ManagerUsersViewModel
                        {
                            User = u,
                            Roles = roles.ToList(),
                            IsLocked = isLocked
                        });
                    }

                    ViewBag.Users = userList;
                    ViewBag.SearchName = searchName;
                    ViewBag.SearchEmail = searchEmail;
                    ViewBag.SearchPhone = searchPhone;
                    ViewBag.LockStatus = lockStatus;

                    return View("Dashboard");

                case "categories":
                    var categories = await _context.Categories
                        .OrderByDescending(c => c.Id)
                        .ToListAsync();

                    return View("_Categories", categories);

                case "settings":
                    ViewBag.ThongTinNhaTro = await _context.ThongTinNhaTros
                        .FirstOrDefaultAsync(t => t.DangSuDung);

                    ViewBag.CaiDatThanhToan = await _context.CaiDatThanhToans
                        .FirstOrDefaultAsync(c => c.DangSuDung);

                    return View("Dashboard");

                default:
                    ViewBag.UserName = User.Identity?.Name ?? "Admin";

                    ViewBag.TotalUsers = await _userManager.Users.CountAsync();
                    ViewBag.TotalTros = await _context.Tros.CountAsync();
                    ViewBag.TotalBookings = await _context.Bookings.CountAsync();
                    ViewBag.TotalHopDongs = await _context.HopDongs.CountAsync();
                    ViewBag.TotalHoaDons = await _context.HoaDons.CountAsync();
                    ViewBag.TotalKhachThues = await _context.KhachThues.CountAsync(k => k.TrangThai == "DangThue");

                    var dashboardNow = DateTime.Now;
                    var dashboardFilterThang = dashboardThang ?? dashboardNow.Month;
                    var dashboardFilterNam = dashboardNam ?? dashboardNow.Year;
                    var dashboardFilterKieuKy = string.IsNullOrWhiteSpace(dashboardKieuKy) ? "Nam" : dashboardKieuKy;
                    var dashboardFilterBieuDo = string.IsNullOrWhiteSpace(dashboardBieuDo) ? "ThoiGian" : dashboardBieuDo;

                    ViewBag.HoaDonChoXacNhan = await _context.HoaDons.CountAsync(h => h.TrangThai == "ChoXacNhan");
                    ViewBag.HoaDonCanThanhToan = await _context.HoaDons.CountAsync(h => h.TrangThai == "ChuaThanhToan" || h.TrangThai == "QuaHan");
                    ViewBag.DoanhThuThangNay = await _context.HoaDons
                        .Where(h => h.TrangThai == "DaThanhToan" && h.Thang == dashboardFilterThang && h.Nam == dashboardFilterNam)
                        .SumAsync(h => h.TongTien);

                    ViewBag.HopDongSapHetHan = await _context.HopDongs.CountAsync(h =>
                        h.NgayKetThuc != null &&
                        h.NgayKetThuc >= dashboardNow.Date &&
                        h.NgayKetThuc <= dashboardNow.Date.AddDays(30) &&
                        h.TrangThai != "DaKetThuc");

                    var phongDangThueIds = await _context.KhachThues
                        .Where(k => k.TrangThai == "DangThue" && k.TroId != null)
                        .Select(k => k.TroId!.Value)
                        .Distinct()
                        .ToListAsync();

                    var phongDaCoHoaDon = await _context.HoaDons
                        .Where(h => h.Thang == dashboardFilterThang && h.Nam == dashboardFilterNam)
                        .Select(h => h.TroId)
                        .Distinct()
                        .ToListAsync();

                    var phongChuaCoHoaDonIds = phongDangThueIds.Except(phongDaCoHoaDon).ToList();

                    ViewBag.PhongChuaCoHoaDon = phongChuaCoHoaDonIds.Count;
                    ViewBag.ThangHienTai = dashboardFilterThang;
                    ViewBag.NamHienTai = dashboardFilterNam;
                    ViewBag.DashboardKieuKy = dashboardFilterKieuKy;
                    ViewBag.DashboardBieuDo = dashboardFilterBieuDo;
                    ViewBag.DashboardTroId = dashboardTroId;

                    ViewBag.CanhBaoPhongChuaCoHoaDon = await _context.Tros
                        .Where(t => phongChuaCoHoaDonIds.Contains(t.Id))
                        .OrderBy(t => t.MaPhong)
                        .Take(6)
                        .ToListAsync();

                    ViewBag.LichSuHoatDong = await _context.LichSuHoatDongs
                        .OrderByDescending(l => l.ThoiGian)
                        .Take(8)
                        .ToListAsync();

                    ViewBag.DanhSachPhong = await _context.Tros
                        .Where(t => !t.IsDeleted)
                        .OrderBy(t => t.MaPhong)
                        .ToListAsync();

                    ViewBag.AvailableRooms = await _context.Tros
                        .CountAsync(t => t.TrangThai == TrangThaiPhong.DangTrong);

                    ViewBag.ProcessingRooms = await _context.Tros
                        .CountAsync(t => t.TrangThai == TrangThaiPhong.DangXuLy);

                    ViewBag.RentedRooms = await _context.Tros
                        .CountAsync(t => t.TrangThai == TrangThaiPhong.DaChoThue);

                    var rentalMonths = Enumerable.Range(0, 6)
                        .Select(i => dashboardNow.Date.AddMonths(-5 + i))
                        .Select(d => new DateTime(d.Year, d.Month, 1))
                        .ToList();

                    var activeContracts = await _context.HopDongs
                        .Where(h => h.TrangThai != "DaKetThuc")
                        .Select(h => new
                        {
                            h.TroId,
                            h.NgayBatDau,
                            h.NgayKetThuc
                        })
                        .ToListAsync();

                    ViewBag.RentalMonths = rentalMonths
                        .Select(x => x.Month + "/" + x.Year)
                        .ToList();

                    ViewBag.RentalCounts = rentalMonths
                        .Select(monthStart =>
                        {
                            var monthEnd = monthStart.AddMonths(1).AddTicks(-1);
                            return activeContracts
                                .Where(h => h.NgayBatDau <= monthEnd && (h.NgayKetThuc == null || h.NgayKetThuc >= monthStart))
                                .Select(h => h.TroId)
                                .Distinct()
                                .Count();
                        })
                        .ToList();

                    // Gộp thống kê doanh thu vào Dashboard để tránh trùng menu.
                    var selectedYear = dashboardFilterNam;
                    var hoaDonDashboard = _context.HoaDons
                        .Include(h => h.Tro)
                        .Include(h => h.User)
                        .AsNoTracking();

                    var hoaDonDaThanhToan = hoaDonDashboard.Where(h => h.TrangThai == "DaThanhToan");
                    var doanhThuFilterQuery = hoaDonDaThanhToan;
                    if (dashboardTroId.HasValue && dashboardTroId.Value > 0)
                    {
                        doanhThuFilterQuery = doanhThuFilterQuery.Where(h => h.TroId == dashboardTroId.Value);
                    }

                    if (dashboardFilterKieuKy == "Thang")
                    {
                        doanhThuFilterQuery = doanhThuFilterQuery.Where(h => h.Thang == dashboardFilterThang && h.Nam == dashboardFilterNam);
                    }
                    else
                    {
                        doanhThuFilterQuery = doanhThuFilterQuery.Where(h => h.Nam == dashboardFilterNam);
                    }

                    ViewBag.DoanhThuNam = await hoaDonDaThanhToan
                        .Where(h => h.Nam == selectedYear)
                        .SumAsync(h => h.TongTien);

                    ViewBag.TongConNoDashboard = await hoaDonDashboard
                        .Where(h => h.TrangThai == "ChuaThanhToan" || h.TrangThai == "QuaHan" || h.TrangThai == "ChoXacNhan")
                        .SumAsync(h => h.TongTien);

                    ViewBag.TongChoXacNhanDashboard = await hoaDonDashboard
                        .Where(h => h.TrangThai == "ChoXacNhan")
                        .SumAsync(h => h.TongTien);

                    if (dashboardFilterBieuDo == "Phong")
                    {
                        var doanhThuTheoPhongRaw = await doanhThuFilterQuery
                            .GroupBy(h => new
                            {
                                h.TroId,
                                MaPhong = h.Tro != null ? h.Tro.MaPhong : "Chưa gán phòng"
                            })
                            .Select(g => new
                            {
                                Label = string.IsNullOrWhiteSpace(g.Key.MaPhong) ? ("Phòng " + g.Key.TroId) : g.Key.MaPhong,
                                DoanhThu = g.Sum(x => x.TongTien),
                                SoHoaDon = g.Count()
                            })
                            .OrderByDescending(x => x.DoanhThu)
                            .Take(12)
                            .ToListAsync();

                        ViewBag.DoanhThuLabels = doanhThuTheoPhongRaw.Select(x => x.Label).ToList();
                        ViewBag.DoanhThuValues = doanhThuTheoPhongRaw.Select(x => x.DoanhThu).ToList();
                        ViewBag.DoanhThuHoaDonCounts = doanhThuTheoPhongRaw.Select(x => x.SoHoaDon).ToList();
                    }
                    else if (dashboardFilterKieuKy == "Thang")
                    {
                        var daysInMonth = DateTime.DaysInMonth(dashboardFilterNam, dashboardFilterThang);
                        var doanhThuTheoNgayRaw = await doanhThuFilterQuery
                            .GroupBy(h => h.NgayLap.Day)
                            .Select(g => new
                            {
                                Ngay = g.Key,
                                DoanhThu = g.Sum(x => x.TongTien),
                                SoHoaDon = g.Count()
                            })
                            .ToListAsync();

                        ViewBag.DoanhThuLabels = Enumerable.Range(1, daysInMonth).Select(i => i.ToString("00") + "/" + dashboardFilterThang).ToList();
                        ViewBag.DoanhThuValues = Enumerable.Range(1, daysInMonth)
                            .Select(i => doanhThuTheoNgayRaw.FirstOrDefault(x => x.Ngay == i)?.DoanhThu ?? 0)
                            .ToList();
                        ViewBag.DoanhThuHoaDonCounts = Enumerable.Range(1, daysInMonth)
                            .Select(i => doanhThuTheoNgayRaw.FirstOrDefault(x => x.Ngay == i)?.SoHoaDon ?? 0)
                            .ToList();
                    }
                    else
                    {
                        var doanhThuTheoThangRaw = await doanhThuFilterQuery
                            .GroupBy(h => h.Thang)
                            .Select(g => new
                            {
                                Thang = g.Key,
                                DoanhThu = g.Sum(x => x.TongTien),
                                SoHoaDon = g.Count()
                            })
                            .ToListAsync();

                        ViewBag.DoanhThuLabels = Enumerable.Range(1, 12).Select(i => "T" + i).ToList();
                        ViewBag.DoanhThuValues = Enumerable.Range(1, 12)
                            .Select(i => doanhThuTheoThangRaw.FirstOrDefault(x => x.Thang == i)?.DoanhThu ?? 0)
                            .ToList();
                        ViewBag.DoanhThuHoaDonCounts = Enumerable.Range(1, 12)
                            .Select(i => doanhThuTheoThangRaw.FirstOrDefault(x => x.Thang == i)?.SoHoaDon ?? 0)
                            .ToList();
                    }

                    ViewBag.TopPhongDoanhThu = await hoaDonDaThanhToan
                        .Where(h => h.Nam == selectedYear)
                        .GroupBy(h => new
                        {
                            h.TroId,
                            MaPhong = h.Tro != null ? h.Tro.MaPhong : "",
                            TenPhong = h.Tro != null ? h.Tro.TieuDe : ""
                        })
                        .Select(g => new
                        {
                            g.Key.TroId,
                            g.Key.MaPhong,
                            g.Key.TenPhong,
                            DoanhThu = g.Sum(x => x.TongTien),
                            SoHoaDon = g.Count()
                        })
                        .OrderByDescending(x => x.DoanhThu)
                        .Take(5)
                        .ToListAsync();

                    ViewBag.ThanhToanGanDay = await _context.LichSuThanhToans
                        .Include(l => l.HoaDon)
                            .ThenInclude(h => h!.Tro)
                        .Include(l => l.HoaDon)
                            .ThenInclude(h => h!.User)
                        .AsNoTracking()
                        .OrderByDescending(l => l.NgayThanhToan)
                        .Take(6)
                        .Select(l => new
                        {
                            l.Id,
                            l.HoaDonId,
                            l.SoTien,
                            l.NgayThanhToan,
                            l.PhuongThuc,
                            MaPhong = l.HoaDon != null && l.HoaDon.Tro != null ? l.HoaDon.Tro.MaPhong : "",
                            KhachThue = l.HoaDon != null && l.HoaDon.User != null ? (l.HoaDon.User.FullName ?? l.HoaDon.User.UserName ?? "Khách thuê") : "Khách thuê"
                        })
                        .ToListAsync();

                    return View("Dashboard");
            }
        }

        // =====================================================
        // XEM CHI TIẾT PHÒNG ADMIN
        // =====================================================
        public async Task<IActionResult> RoomDetail(int id)
        {
            var room = await _context.Tros
                .Include(t => t.User)
                .Include(t => t.Category)
                .Include(t => t.AnhPhongs)
                .Include(t => t.TroDichVus)
                    .ThenInclude(tdv => tdv.DichVu)
                .FirstOrDefaultAsync(t => t.Id == id);

            if (room == null)
            {
                return NotFound();
            }

            var khachThue = await _context.KhachThues
                .FirstOrDefaultAsync(k => k.TroId == room.Id && k.TrangThai == "DangThue");

            ViewBag.KhachThue = khachThue;
            ViewBag.ActiveSection = "rooms";

            return View("AdminRoomDetail", room);
        }

        // =====================================================
        // ẨN / HIỆN ĐÁNH GIÁ
        // =====================================================
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> ToggleReview(int id)
        {
            var review = await _context.Reviews.FindAsync(id);

            if (review != null)
            {
                review.IsHidden = !review.IsHidden;
                await _context.SaveChangesAsync();

                return RedirectToAction("Details", "Tro", new { id = review.TroId });
            }

            return RedirectToAction("Index", "Home");
        }

        // =====================================================
        // XÓA ĐÁNH GIÁ
        // =====================================================
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> DeleteReview(int id)
        {
            var review = await _context.Reviews.FindAsync(id);

            if (review != null)
            {
                int troId = review.TroId;

                _context.Reviews.Remove(review);
                await _context.SaveChangesAsync();

                return RedirectToAction("Details", "Tro", new { id = troId });
            }

            return RedirectToAction("Index", "Home");
        }

        // =====================================================
        // DUYỆT YÊU CẦU THUÊ PHÒNG -> TẠO KHÁCH THUÊ + HỢP ĐỒNG
        // =====================================================
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ApproveBooking(int bookingId)
        {
            var booking = await _context.Bookings
                .Include(b => b.User)
                .Include(b => b.Tro)
                .FirstOrDefaultAsync(b => b.Id == bookingId);

            if (booking == null)
            {
                return NotFound();
            }

            if (booking.TrangThai != "ChoDuyet")
            {
                TempData["Error"] = "Yêu cầu này đã được xử lý trước đó.";
                return RedirectToAction("Dashboard", new { section = "bookings" });
            }

            if (booking.Tro == null || booking.User == null)
            {
                TempData["Error"] = "Yêu cầu thiếu thông tin phòng hoặc người dùng.";
                return RedirectToAction("Dashboard", new { section = "bookings" });
            }

            var daCoKhachThue = await _context.KhachThues
                .AnyAsync(k => k.UserId == booking.UserId && k.TrangThai == "DangThue");

            if (daCoKhachThue)
            {
                TempData["Error"] = "Tài khoản này đang có hồ sơ khách thuê đang hoạt động.";
                return RedirectToAction("Dashboard", new { section = "bookings" });
            }

            var trangThaiCoc = booking.TienCoc > 0 ? "ChuaThu" : "KhongYeuCau";

            var khachThue = new KhachThue
            {
                MaKhachThue = await TaoMaKhachThueAsync(),
                HoTen = booking.HoTen ?? booking.User.FullName ?? booking.User.Email ?? "Khách thuê",
                SoCCCD = booking.SoCCCD ?? "000000000000",
                SoDienThoai = booking.SoDienThoai ?? booking.User.PhoneNumber ?? "0000000000",
                Email = booking.Email ?? booking.User.Email ?? string.Empty,
                TroId = booking.TroId,
                NgayVaoO = booking.NgayNhan,
                TrangThai = "DangThue",
                UserId = booking.UserId,
                TienCocYeuCau = booking.TienCoc,
                TienCocDaThu = 0,
                TrangThaiCoc = trangThaiCoc,
                GhiChuCoc = booking.GhiChu
            };

            _context.KhachThues.Add(khachThue);

            booking.TrangThai = "HoanTat";
            booking.NgayDuyet = DateTime.Now;
            booking.Tro.TrangThai = TrangThaiPhong.DaChoThue;

            booking.User.FullName = khachThue.HoTen;
            booking.User.PhoneNumber = khachThue.SoDienThoai;
            booking.User.Address = booking.DiaChi ?? booking.User.Address ?? string.Empty;

            if (!await _roleManager.RoleExistsAsync("Khachthue"))
            {
                await _roleManager.CreateAsync(new IdentityRole("Khachthue"));
            }

            if (!await _userManager.IsInRoleAsync(booking.User, "Khachthue"))
            {
                await _userManager.AddToRoleAsync(booking.User, "Khachthue");
            }

            if (await _userManager.IsInRoleAsync(booking.User, "User"))
            {
                await _userManager.RemoveFromRoleAsync(booking.User, "User");
            }

            await _context.SaveChangesAsync();

            var hopDong = new HopDong
            {
                SoHopDong = "HD" + DateTime.Now.ToString("yyyyMMddHHmmss"),
                BookingId = booking.Id,
                TroId = booking.TroId,
                KhachThueId = khachThue.Id,
                UserId = booking.UserId,
                NgayBatDau = booking.NgayNhan,
                NgayKetThuc = booking.NgayNhan.AddMonths(6),
                GiaThueHangThang = booking.Tro.Gia,
                TienCoc = booking.TienCoc,
                TienCocDaThu = 0,
                TrangThaiCoc = trangThaiCoc,
                TrangThai = "DangHieuLuc",
                NgayTao = DateTime.Now,
                DieuKhoan = "Hợp đồng được tạo tự động sau khi Admin duyệt yêu cầu thuê phòng.",
                GhiChu = booking.GhiChu
            };

            _context.HopDongs.Add(hopDong);

            _context.Notifications.Add(new Notification
            {
                UserId = booking.UserId,
                CreatedAt = DateTime.Now,
                IsRead = false,
                Message = $"Yêu cầu thuê phòng {booking.Tro.MaPhong} đã được duyệt. Tài khoản của bạn đã trở thành khách thuê.",
                Url = "/Khachthue/Dashboard"
            });

            _context.LichSuHoatDongs.Add(new LichSuHoatDong
            {
                LoaiHoatDong = "Booking",
                NoiDung = $"Đã duyệt {khachThue.HoTen} thuê phòng {booking.Tro.MaPhong}.",
                Link = "/Admin/Dashboard?section=bookings",
                NguoiThucHienId = User.FindFirstValue(ClaimTypes.NameIdentifier),
                TenNguoiThucHien = User.Identity?.Name,
                ThoiGian = DateTime.Now
            });

            await _context.SaveChangesAsync();

            TempData["Success"] = "Đã duyệt yêu cầu, tạo khách thuê, gán role Khachthue và tạo hợp đồng.";
            return RedirectToAction("Dashboard", new { section = "bookings" });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> RejectBooking(int bookingId, string? lyDoTuChoi)
        {
            var booking = await _context.Bookings
                .Include(b => b.Tro)
                .FirstOrDefaultAsync(b => b.Id == bookingId);

            if (booking == null) return NotFound();

            booking.TrangThai = "DaTuChoi";
            booking.LyDoTuChoi = lyDoTuChoi;
            booking.NgayDuyet = DateTime.Now;

            if (booking.Tro != null && booking.Tro.TrangThai == TrangThaiPhong.DangXuLy)
            {
                booking.Tro.TrangThai = TrangThaiPhong.DangTrong;
            }

            _context.Notifications.Add(new Notification
            {
                UserId = booking.UserId,
                CreatedAt = DateTime.Now,
                IsRead = false,
                Message = $"Yêu cầu thuê phòng {booking.Tro?.MaPhong} đã bị từ chối.",
                Url = "/Tro/YeuCauCuaToi"
            });

            await _context.SaveChangesAsync();
            TempData["Success"] = "Đã từ chối yêu cầu và trả phòng về trạng thái đang trống.";
            return RedirectToAction("Dashboard", new { section = "bookings" });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CapNhatYeuCauLienHe(int id, string trangThai)
        {
            var yeuCau = await _context.YeuCauLienHes.FindAsync(id);
            if (yeuCau == null) return NotFound();

            if (trangThai != "DaLienHe" && trangThai != "DaXuLy")
            {
                trangThai = "Moi";
            }

            yeuCau.TrangThai = trangThai;
            yeuCau.NgayXuLy = DateTime.Now;

            await _context.SaveChangesAsync();
            TempData["Success"] = "Đã cập nhật trạng thái yêu cầu liên hệ.";
            return RedirectToAction("Dashboard", new { section = "contacts" });
        }

        // =====================================================
        // GỬI EMAIL XÁC NHẬN
        // =====================================================
        private async Task SendSuccessEmail(Booking booking)
        {
            var email = booking.User.Email;
            var subject = "Xác nhận đặt phòng thành công - House88";

            var body = $@"
                <h3>Chào {booking.User.FullName},</h3>
                <p>Chúc mừng! Đơn đặt cọc cho phòng <b>{booking.Tro.TieuDe}</b> của bạn đã được xác nhận thành công.</p>
                <p><b>Thông tin chi tiết:</b></p>
                <ul>
                    <li>Mã đặt phòng: #{booking.Id}</li>
                    <li>Số tiền cọc đã nhận: {booking.TienCoc:N0} VNĐ</li>
                </ul>
                <p>Cảm ơn bạn đã tin dùng dịch vụ của House88. Vui lòng liên hệ Admin để nhận phòng.</p>
            ";

            using (var message = new System.Net.Mail.MailMessage())
            {
                message.To.Add(new System.Net.Mail.MailAddress(email));
                message.From = new System.Net.Mail.MailAddress("tamv5771@gmail.com", "House88");
                message.Subject = subject;
                message.Body = body;
                message.IsBodyHtml = true;

                using (var client = new System.Net.Mail.SmtpClient("smtp.gmail.com", 587))
                {
                    client.EnableSsl = true;
                    client.Credentials = new System.Net.NetworkCredential(
                        "tamv5771@gmail.com",
                        "okfz qiob zlym somn");

                    await client.SendMailAsync(message);
                }
            }
        }

        // =====================================================
        // DUYỆT TRẢ PHÒNG
        // =====================================================
        [HttpPost]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> ApproveCheckout(int bookingId)
        {
            var booking = await _context.Bookings
                .Include(b => b.Tro)
                .Include(b => b.User)
                .FirstOrDefaultAsync(b => b.Id == bookingId);

            if (booking == null)
            {
                return NotFound();
            }

            booking.TrangThai = "DaTraPhong";

            if (booking.Tro != null)
            {
                booking.Tro.TrangThai = TrangThaiPhong.DangTrong;
            }

            var hopDong = await _context.HopDongs
                .FirstOrDefaultAsync(h => h.BookingId == booking.Id);

            if (hopDong != null)
            {
                hopDong.TrangThai = "DaKetThuc";
                hopDong.NgayKetThuc = DateTime.Now;
            }

            var thankYouNote = new Notification
            {
                UserId = booking.UserId,
                CreatedAt = DateTime.Now,
                IsRead = false,
                Message = $"✨ [Thư cảm ơn] House88 chân thành cảm ơn bạn {booking.User?.FullName} đã tin tưởng sử dụng dịch vụ thuê phòng '{booking.Tro?.TieuDe}'. " +
                          "Yêu cầu trả phòng của bạn đã hoàn tất. Chúc bạn nhiều sức khỏe và hy vọng sẽ sớm gặp lại bạn!",
                Url = "/Khachthue/Bookings"
            };

            _context.Notifications.Add(thankYouNote);

            await _context.SaveChangesAsync();

            TempData["Success"] = "Đã duyệt trả phòng, kết thúc hợp đồng và gửi thư cảm ơn cho khách.";
            return RedirectToAction("Dashboard", new { section = "bookings" });
        }
		// =====================================================
		// HELPER: LẤY DANH SÁCH PHÒNG ĐANG TRỐNG
		// =====================================================
		private async Task<List<SelectListItem>> GetDanhSachPhongTrongAsync()
		{
			return await _context.Tros
				.Where(t => t.TrangThai == TrangThaiPhong.DangTrong)
				.OrderBy(t => t.MaPhong)
				.Select(t => new SelectListItem
				{
					Value = t.Id.ToString(),
					Text = t.MaPhong + " - " + t.TieuDe
				})
				.ToListAsync();
		}
		// =====================================================
		// HELPER: TẠO MÃ KHÁCH THUÊ
		// =====================================================
		private async Task<string> TaoMaKhachThueAsync()
		{
			var soLuong = await _context.KhachThues.CountAsync() + 1;
			return "KT" + soLuong.ToString("D3");
		}
		// =====================================================
		// GET: FORM THÊM KHÁCH THUÊ + CẤP TÀI KHOẢN
		// =====================================================
		[HttpGet]
		public async Task<IActionResult> CreateKhachThue()
		{
            ViewBag.ActiveSection = "tenants";
            var model = new CreateKhachThueViewModel
            {
                NgayVaoO = DateTime.Today,
                NgayBatDauHopDong = DateTime.Today,
                NgayThuCoc = DateTime.Today,
                TrangThai = "DangThue",
                DanhSachPhong = await GetDanhSachPhongTrongAsync()
            };

            return View(model);
		}
		// =====================================================
		// POST: THÊM KHÁCH THUÊ + TẠO TÀI KHOẢN IDENTITY
		// =====================================================
		[HttpPost]
		[ValidateAntiForgeryToken]
		public async Task<IActionResult> CreateKhachThue(CreateKhachThueViewModel model)
		{
			if (!ModelState.IsValid)
			{
				model.DanhSachPhong = await GetDanhSachPhongTrongAsync();
				return View(model);
			}

			var emailDaTonTai = await _userManager.FindByEmailAsync(model.Email);
			if (emailDaTonTai != null)
			{
				ModelState.AddModelError("Email", "Email này đã tồn tại trong hệ thống.");
				model.DanhSachPhong = await GetDanhSachPhongTrongAsync();
				return View(model);
			}

			var cccdDaTonTai = await _context.KhachThues
				.AnyAsync(k => k.SoCCCD == model.SoCCCD);

			if (cccdDaTonTai)
			{
				ModelState.AddModelError("SoCCCD", "Số CCCD này đã tồn tại trong hệ thống.");
				model.DanhSachPhong = await GetDanhSachPhongTrongAsync();
				return View(model);
			}

			var phong = await _context.Tros
				.FirstOrDefaultAsync(t => t.Id == model.TroId);

			if (phong == null)
			{
				ModelState.AddModelError("TroId", "Phòng không tồn tại.");
				model.DanhSachPhong = await GetDanhSachPhongTrongAsync();
				return View(model);
			}

			if (phong.TrangThai != TrangThaiPhong.DangTrong)
			{
				ModelState.AddModelError("TroId", "Phòng này hiện không còn trống.");
				model.DanhSachPhong = await GetDanhSachPhongTrongAsync();
				return View(model);
			}

			var user = new ApplicationUser
			{
				UserName = model.Email,
				Email = model.Email,
				FullName = model.HoTen,
				PhoneNumber = model.SoDienThoai,
				Address = ""
			};

			var createUserResult = await _userManager.CreateAsync(user, model.Password);

			if (!createUserResult.Succeeded)
			{
				foreach (var error in createUserResult.Errors)
				{
					ModelState.AddModelError("", error.Description);
				}

				model.DanhSachPhong = await GetDanhSachPhongTrongAsync();
				return View(model);
			}

			if (!await _roleManager.RoleExistsAsync("Khachthue"))
			{
				await _roleManager.CreateAsync(new IdentityRole("Khachthue"));
			}

			await _userManager.AddToRoleAsync(user, "Khachthue");

			var khachThue = new KhachThue
			{
				MaKhachThue = await TaoMaKhachThueAsync(),
				HoTen = model.HoTen,
				SoCCCD = model.SoCCCD,
				SoDienThoai = model.SoDienThoai,
				Email = model.Email,
				TroId = model.TroId,
				NgayVaoO = model.NgayVaoO,
				TrangThai = model.TrangThai,
				UserId = user.Id
			};

            var trangThaiCoc = "ChuaThu";

            if (model.TienCocDaThu <= 0)
            {
                trangThaiCoc = "ChuaThu";
            }
            else if (model.TienCocDaThu < phong.TienCoc)
            {
                trangThaiCoc = "ThuMotPhan";
            }
            else
            {
                trangThaiCoc = "DaThu";
            }

            khachThue.TienCocYeuCau = phong.TienCoc;
            khachThue.TienCocDaThu = model.TienCocDaThu;
            khachThue.NgayThuCoc = model.TienCocDaThu > 0 ? model.NgayThuCoc ?? DateTime.Now : null;
            khachThue.TrangThaiCoc = trangThaiCoc;
            khachThue.GhiChuCoc = model.GhiChuCoc;

            _context.KhachThues.Add(khachThue);

            phong.TrangThai = TrangThaiPhong.DaChoThue;

            await _context.SaveChangesAsync();

            var hopDong = new HopDong
            {
                SoHopDong = "HD" + DateTime.Now.ToString("yyyyMMddHHmmss"),

                BookingId = null,
                TroId = phong.Id,
                KhachThueId = khachThue.Id,
                UserId = user.Id,

                NgayBatDau = model.NgayBatDauHopDong,
                NgayKetThuc = model.NgayKetThucHopDong,

                GiaThueHangThang = phong.Gia,
                TienCoc = phong.TienCoc,
                TienCocDaThu = model.TienCocDaThu,
                NgayThuCoc = model.TienCocDaThu > 0 ? model.NgayThuCoc ?? DateTime.Now : null,
                TrangThaiCoc = trangThaiCoc,

                TrangThai = "DangHieuLuc",
                NgayTao = DateTime.Now,
                DieuKhoan = model.DieuKhoanHopDong,
                GhiChu = model.GhiChuCoc
            };

            _context.HopDongs.Add(hopDong);

            await _context.SaveChangesAsync();

            TempData["Success"] = "Đã thêm khách thuê và cấp tài khoản đăng nhập thành công.";

			return RedirectToAction("Dashboard", "Admin", new { section = "users" });
		}
        // =====================================================
        // HELPER: LOAD DANH SÁCH PHÒNG CHO KHÁCH THUÊ
        // =====================================================
        private async Task<List<SelectListItem>> GetDanhSachPhongChoKhachAsync(int? currentTroId = null)
        {
            return await _context.Tros
                .Where(t => t.TrangThai == TrangThaiPhong.DangTrong || t.Id == currentTroId)
                .OrderBy(t => t.MaPhong)
                .Select(t => new SelectListItem
                {
                    Value = t.Id.ToString(),
                    Text = t.MaPhong + " - " + t.TieuDe + " - " + t.TrangThai.ToString()
                })
                .ToListAsync();
        }
        // =====================================================
        // GET: SỬA KHÁCH THUÊ
        // =====================================================
        [HttpGet]
        public async Task<IActionResult> EditKhachThue(int id)
        {
            ViewBag.ActiveSection = "tenants";
            var khachThue = await _context.KhachThues
                .Include(k => k.User)
                .Include(k => k.Tro)
                .FirstOrDefaultAsync(k => k.Id == id);

            if (khachThue == null)
            {
                return NotFound();
            }

            var model = new EditKhachThueViewModel
            {
                Id = khachThue.Id,
                MaKhachThue = khachThue.MaKhachThue,
                HoTen = khachThue.HoTen,
                SoCCCD = khachThue.SoCCCD,
                SoDienThoai = khachThue.SoDienThoai,
                Email = khachThue.Email,
                TroId = khachThue.TroId,
                NgayVaoO = khachThue.NgayVaoO,
                TrangThai = khachThue.TrangThai,
                UserId = khachThue.UserId,
                DanhSachPhong = await GetDanhSachPhongChoKhachAsync(khachThue.TroId)
            };

            return View("EditKhachThue", model);
        }

        // =====================================================
        // POST: SỬA KHÁCH THUÊ
        // =====================================================
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EditKhachThue(EditKhachThueViewModel model)
        {
            if (!ModelState.IsValid)
            {
                model.DanhSachPhong = await GetDanhSachPhongChoKhachAsync(model.TroId);
                return View("EditKhachThue", model);
            }

            var khachThue = await _context.KhachThues
                .Include(k => k.User)
                .FirstOrDefaultAsync(k => k.Id == model.Id);

            if (khachThue == null)
            {
                return NotFound();
            }

            var cccdDaTonTai = await _context.KhachThues
                .AnyAsync(k => k.SoCCCD == model.SoCCCD && k.Id != model.Id);

            if (cccdDaTonTai)
            {
                ModelState.AddModelError("SoCCCD", "Số CCCD này đã tồn tại.");
                model.DanhSachPhong = await GetDanhSachPhongChoKhachAsync(model.TroId);
                return View("EditKhachThue", model);
            }

            var emailUserDaTonTai = await _userManager.FindByEmailAsync(model.Email);
            if (emailUserDaTonTai != null && emailUserDaTonTai.Id != khachThue.UserId)
            {
                ModelState.AddModelError("Email", "Email này đã tồn tại trong hệ thống.");
                model.DanhSachPhong = await GetDanhSachPhongChoKhachAsync(model.TroId);
                return View("EditKhachThue", model);
            }

            var oldTroId = khachThue.TroId;

            khachThue.HoTen = model.HoTen.Trim();
            khachThue.SoCCCD = model.SoCCCD.Trim();
            khachThue.SoDienThoai = model.SoDienThoai.Trim();
            khachThue.Email = model.Email.Trim();
            khachThue.TroId = model.TroId;
            khachThue.NgayVaoO = model.NgayVaoO;
            khachThue.TrangThai = model.TrangThai;

            if (khachThue.User != null)
            {
                khachThue.User.FullName = model.HoTen.Trim();
                khachThue.User.PhoneNumber = model.SoDienThoai.Trim();
                khachThue.User.Email = model.Email.Trim();
                khachThue.User.UserName = model.Email.Trim();

                await _userManager.UpdateAsync(khachThue.User);
            }

            if (oldTroId != model.TroId)
            {
                if (oldTroId.HasValue)
                {
                    var oldPhong = await _context.Tros.FindAsync(oldTroId.Value);
                    if (oldPhong != null)
                    {
                        oldPhong.TrangThai = TrangThaiPhong.DangTrong;
                    }
                }

                if (model.TroId.HasValue)
                {
                    var newPhong = await _context.Tros.FindAsync(model.TroId.Value);
                    if (newPhong != null)
                    {
                        newPhong.TrangThai = TrangThaiPhong.DaChoThue;
                    }
                }
            }

            await _context.SaveChangesAsync();

            TempData["Success"] = "Cập nhật thông tin khách thuê thành công.";
            return RedirectToAction("KhachThues", "Admin");
        }
        // =====================================================
        // SƠ ĐỒ TÌNH TRẠNG PHÒNG
        // =====================================================
        [HttpGet]
        public async Task<IActionResult> RoomStatus(string keyword, int? status)
        {
            ViewBag.ActiveSection = "room-status";

            var roomQuery = _context.Tros
                .Include(t => t.Category)
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(keyword))
            {
                var lowerKeyword = keyword.ToLower();

                roomQuery = roomQuery.Where(t =>
                    t.MaPhong.ToLower().Contains(lowerKeyword) ||
                    t.TieuDe.ToLower().Contains(lowerKeyword));
            }

            if (status.HasValue)
            {
                roomQuery = roomQuery.Where(t => (int)t.TrangThai == status.Value);
            }

            var rooms = await roomQuery
                .OrderBy(t => t.MaPhong)
                .ToListAsync();

            var khachDangThue = await _context.KhachThues
                .Where(k => k.TrangThai == "DangThue" && k.TroId != null)
                .OrderByDescending(k => k.NgayVaoO)
                .ToListAsync();

            var data = rooms.Select(room =>
            {
                var khach = khachDangThue
                    .FirstOrDefault(k => k.TroId == room.Id);

                return new RoomStatusViewModel
                {
                    TroId = room.Id,
                    MaPhong = room.MaPhong,
                    TieuDe = room.TieuDe,
                    Gia = room.Gia,
                    TienCoc = room.TienCoc,
                    DienTich = room.DienTich,
                    TrangThai = room.TrangThai,
                    TenDanhMuc = room.Category != null ? room.Category.TenDanhMuc : null,

                    KhachThueId = khach?.Id,
                    TenKhachThue = khach?.HoTen,
                    SoDienThoai = khach?.SoDienThoai,
                    NgayVaoO = khach?.NgayVaoO
                };
            }).ToList();

            ViewBag.Keyword = keyword;
            ViewBag.Status = status;

            ViewBag.TotalRooms = data.Count;
            ViewBag.AvailableRooms = data.Count(x => x.CssClass == "available");
            ViewBag.OccupiedRooms = data.Count(x => x.CssClass == "occupied");
            ViewBag.ProcessingRooms = data.Count(x => x.CssClass == "processing");

            return View("RoomStatus", data);
        }
        [HttpGet]
        public async Task<IActionResult> TraPhong(int id)
        {
            var khachThue = await _context.KhachThues
                .Include(k => k.Tro)
                .Include(k => k.User)
                .FirstOrDefaultAsync(k => k.Id == id);

            if (khachThue == null)
            {
                return NotFound();
            }

            if (khachThue.TrangThai != "DangThue")
            {
                TempData["Error"] = "Khách thuê này không còn ở trạng thái đang thuê.";
                return RedirectToAction("KhachThues", "Admin");
            }

            var hopDong = await _context.HopDongs
                .FirstOrDefaultAsync(h =>
                    h.KhachThueId == khachThue.Id &&
                    h.TrangThai == "DangHieuLuc");

            var tongHoaDonChuaThanhToan = await _context.HoaDons
                .Where(h =>
                    h.UserId == khachThue.UserId &&
                    h.TroId == khachThue.TroId &&
                    h.TrangThai != "DaThanhToan")
                .SumAsync(h => h.TongTien);

            var tienHoanCoc = khachThue.TienCocDaThu - tongHoaDonChuaThanhToan;

            var model = new TraPhongViewModel
            {
                KhachThueId = khachThue.Id,
                TroId = khachThue.TroId,
                HopDongId = hopDong?.Id,

                HoTen = khachThue.HoTen,
                SoDienThoai = khachThue.SoDienThoai,
                Email = khachThue.Email,

                MaPhong = khachThue.Tro?.MaPhong ?? "",
                TenPhong = khachThue.Tro?.TieuDe ?? "",

                NgayVaoO = khachThue.NgayVaoO,
                NgayTraPhong = DateTime.Today,

                TienCocDaThu = khachThue.TienCocDaThu,
                TongHoaDonChuaThanhToan = tongHoaDonChuaThanhToan,

                TienKhauTruCoc = 0,
                TienHoanCoc = tienHoanCoc > 0 ? tienHoanCoc : 0,
                KhachConPhaiTra = tienHoanCoc < 0 ? Math.Abs(tienHoanCoc) : 0
            };

            return View("TraPhong", model);
        }
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> TraPhong(TraPhongViewModel model)
        {
            var khachThue = await _context.KhachThues
                .Include(k => k.Tro)
                .Include(k => k.User)
                .FirstOrDefaultAsync(k => k.Id == model.KhachThueId);

            if (khachThue == null)
            {
                return NotFound();
            }

            var tongHoaDonChuaThanhToan = await _context.HoaDons
                .Where(h =>
                    h.UserId == khachThue.UserId &&
                    h.TroId == khachThue.TroId &&
                    h.TrangThai != "DaThanhToan")
                .SumAsync(h => h.TongTien);

            var tienConLaiSauTru = khachThue.TienCocDaThu
                                   - tongHoaDonChuaThanhToan
                                   - model.TienKhauTruCoc;

            var tienHoanCoc = tienConLaiSauTru > 0 ? tienConLaiSauTru : 0;
            var khachConPhaiTra = tienConLaiSauTru < 0 ? Math.Abs(tienConLaiSauTru) : 0;

            khachThue.TrangThai = "DaRoiDi";
            khachThue.NgayRoiDi = model.NgayTraPhong;
            khachThue.TienKhauTruCoc = model.TienKhauTruCoc;
            khachThue.TienHoanCoc = tienHoanCoc;
            khachThue.GhiChuCoc = model.GhiChuTraPhong;

            if (model.TienKhauTruCoc > 0 || tongHoaDonChuaThanhToan > 0)
            {
                khachThue.TrangThaiCoc = "DaKhauTru";
            }
            else
            {
                khachThue.TrangThaiCoc = "DaHoan";
            }

            if (khachThue.Tro != null)
            {
                khachThue.Tro.TrangThai = TrangThaiPhong.DangTrong;
            }

            var hopDong = await _context.HopDongs
                .FirstOrDefaultAsync(h =>
                    h.KhachThueId == khachThue.Id &&
                    h.TrangThai == "DangHieuLuc");

            if (hopDong != null)
            {
                hopDong.TrangThai = "DaKetThuc";
                hopDong.NgayKetThuc = model.NgayTraPhong;
                hopDong.GhiChu = model.GhiChuTraPhong;
            }

            if (khachThue.User != null)
            {
                khachThue.User.LockoutEnabled = true;
                khachThue.User.LockoutEnd = DateTimeOffset.MaxValue;
            }

            await _context.SaveChangesAsync();

            TempData["Success"] =
                $"Đã trả phòng cho khách {khachThue.HoTen}. " +
                $"Hoàn cọc: {tienHoanCoc:N0} đ. " +
                $"Khách còn phải trả: {khachConPhaiTra:N0} đ.";

            return RedirectToAction("RoomStatus", "Admin");
        }
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ChangeRoomStatus(int id, TrangThaiPhong status)
        {
            var room = await _context.Tros.FindAsync(id);

            if (room == null)
            {
                TempData["Error"] = "Không tìm thấy phòng trọ.";
                return RedirectToAction("Dashboard", new { section = "rooms" });
            }

            var loi = await KiemTraDoiTrangThaiPhongAsync(room.Id, status);
            if (!string.IsNullOrEmpty(loi))
            {
                TempData["Error"] = loi;
                return RedirectToAction("Dashboard", new { section = "rooms" });
            }

            room.TrangThai = status;

            await _context.SaveChangesAsync();

            TempData["Success"] = "Cập nhật trạng thái phòng thành công.";
            return RedirectToAction("Dashboard", new { section = "rooms" });
        }
    }
}