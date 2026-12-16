using BaiCuoiKy.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace BaiCuoiKy.Controllers
{
    [Authorize(Roles = "Admin")]
    public class AdminHopDongController : Controller
    {
        private readonly AppDbContext _context;

        public AdminHopDongController(AppDbContext context)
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

        public async Task<IActionResult> Index(string? trangThai, string? canhBao, string? coc)
        {
            ViewBag.ActiveSection = "hopdong";

            var now = DateTime.Now.Date;
            var sapHetHan = now.AddDays(30);

            var allQuery = _context.HopDongs.AsQueryable();
            ViewBag.TotalContracts = await allQuery.CountAsync();
            ViewBag.ActiveContracts = await allQuery.CountAsync(h => h.TrangThai == "DangHieuLuc");
            ViewBag.WarningContracts = await allQuery.CountAsync(h =>
                h.NgayKetThuc != null && h.NgayKetThuc >= now && h.NgayKetThuc <= sapHetHan && h.TrangThai != "DaKetThuc");
            ViewBag.EndedContracts = await allQuery.CountAsync(h => h.TrangThai == "DaKetThuc");
            ViewBag.ChuaThuCoc = await allQuery.CountAsync(h => h.TrangThaiCoc == "ChuaThu");
            ViewBag.DaThuCoc = await allQuery.CountAsync(h => h.TrangThaiCoc == "DaThu" || h.TienCocDaThu > 0);

            var query = _context.HopDongs
                .Include(h => h.User)
                .Include(h => h.Tro)
                .Include(h => h.Booking)
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(trangThai))
            {
                query = query.Where(h => h.TrangThai == trangThai);
            }

            if (canhBao == "SapHetHan")
            {
                query = query.Where(h =>
                    h.NgayKetThuc != null &&
                    h.NgayKetThuc >= now &&
                    h.NgayKetThuc <= sapHetHan &&
                    h.TrangThai != "DaKetThuc");
            }

            if (!string.IsNullOrWhiteSpace(coc))
            {
                if (coc == "ChuaThu")
                {
                    query = query.Where(h => h.TrangThaiCoc == "ChuaThu" && h.TienCocDaThu <= 0);
                }
                else if (coc == "DaThu")
                {
                    query = query.Where(h => h.TrangThaiCoc == "DaThu" || h.TienCocDaThu > 0);
                }
            }

            ViewBag.TrangThai = trangThai;
            ViewBag.CanhBao = canhBao;
            ViewBag.Coc = coc;

            var hopDongs = await query
                .OrderBy(h => h.NgayKetThuc ?? DateTime.MaxValue)
                .ThenByDescending(h => h.NgayTao)
                .ToListAsync();

            return View(hopDongs);
        }

        public async Task<IActionResult> Details(int id)
        {
            ViewBag.ActiveSection = "hopdong";

            var hopDong = await _context.HopDongs
                .Include(h => h.User)
                .Include(h => h.Tro)
                .Include(h => h.Booking)
                .FirstOrDefaultAsync(h => h.Id == id);

            if (hopDong == null)
            {
                return NotFound();
            }

            return View(hopDong);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> KetThuc(int id)
        {

            var hopDong = await _context.HopDongs
                .Include(h => h.Tro)
                .Include(h => h.Booking)
                .FirstOrDefaultAsync(h => h.Id == id);

            if (hopDong == null)
            {
                return NotFound();
            }

            hopDong.TrangThai = "DaKetThuc";
            hopDong.NgayKetThuc = DateTime.Now;

            if (hopDong.Tro != null)
            {
                hopDong.Tro.TrangThai = TrangThaiPhong.DangTrong;
            }

            if (hopDong.Booking != null)
            {
                hopDong.Booking.TrangThai = "DaTraPhong";
            }

            GhiLichSuHoatDong(
                "HopDong",
                $"Admin đã kết thúc hợp đồng #{hopDong.Id} phòng {hopDong.Tro?.MaPhong ?? hopDong.Tro?.TieuDe}.",
                Url.Action("Index", "AdminHopDong")
            );

            await _context.SaveChangesAsync();

            TempData["Success"] = "Đã kết thúc hợp đồng và đưa phòng về trạng thái đang trống.";
            return RedirectToAction(nameof(Index));
        }
    }
}
