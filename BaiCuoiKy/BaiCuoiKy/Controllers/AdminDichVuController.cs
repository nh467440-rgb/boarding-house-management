using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using BaiCuoiKy.Models;

namespace BaiCuoiKy.Controllers
{
    [Authorize(Roles = "Admin")]
    public class AdminDichVuController : Controller
    {
        private readonly AppDbContext _context;

        public AdminDichVuController(AppDbContext context)
        {
            _context = context;
        }

        public async Task<IActionResult> Index(string? trangThai)
        {
            ViewBag.ActiveSection = "dichvu";
            ViewBag.TrangThai = trangThai;

            var query = _context.DichVus.AsQueryable();

            if (!string.IsNullOrWhiteSpace(trangThai) && Enum.TryParse<TrangThaiDichVu>(trangThai, out var status))
            {
                query = query.Where(d => d.TrangThaiDichVu == status);
            }

            var dichVus = await query
                .OrderBy(d => d.TrangThaiDichVu == TrangThaiDichVu.HoatDong ? 0 : d.TrangThaiDichVu == TrangThaiDichVu.Nhap ? 1 : 2)
                .ThenByDescending(d => d.Id)
                .ToListAsync();

            ViewBag.SoNhap = await _context.DichVus.CountAsync(d => d.TrangThaiDichVu == TrangThaiDichVu.Nhap);
            ViewBag.SoHoatDong = await _context.DichVus.CountAsync(d => d.TrangThaiDichVu == TrangThaiDichVu.HoatDong);
            ViewBag.SoNgung = await _context.DichVus.CountAsync(d => d.TrangThaiDichVu == TrangThaiDichVu.Ngung);

            return View(dichVus);
        }

        [HttpGet]
        public IActionResult Create()
        {
            ViewBag.ActiveSection = "dichvu";
            return View(new DichVu { TrangThaiDichVu = TrangThaiDichVu.HoatDong, TrangThai = true });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(DichVu dichVu)
        {
            ViewBag.ActiveSection = "dichvu";

            if (ModelState.IsValid)
            {
                DongBoTrangThaiCu(dichVu);
                _context.DichVus.Add(dichVu);
                await _context.SaveChangesAsync();
                TempData["Success"] = "Thêm dịch vụ thành công!";
                return RedirectToAction(nameof(Index));
            }

            return View(dichVu);
        }

        [HttpGet]
        public async Task<IActionResult> Edit(int id)
        {
            ViewBag.ActiveSection = "dichvu";

            var dichVu = await _context.DichVus.FindAsync(id);
            if (dichVu == null) return NotFound();

            return View(dichVu);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, DichVu dichVu)
        {
            ViewBag.ActiveSection = "dichvu";

            if (id != dichVu.Id) return NotFound();

            if (ModelState.IsValid)
            {
                try
                {
                    DongBoTrangThaiCu(dichVu);
                    _context.Update(dichVu);
                    await _context.SaveChangesAsync();
                    TempData["Success"] = "Cập nhật dịch vụ thành công!";
                    return RedirectToAction(nameof(Index));
                }
                catch (DbUpdateConcurrencyException)
                {
                    if (!DichVuExists(dichVu.Id)) return NotFound();
                    throw;
                }
            }

            return View(dichVu);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DoiTrangThai(int id, TrangThaiDichVu trangThaiMoi)
        {
            var dichVu = await _context.DichVus.FindAsync(id);
            if (dichVu == null) return NotFound();

            dichVu.TrangThaiDichVu = trangThaiMoi;
            DongBoTrangThaiCu(dichVu);

            await _context.SaveChangesAsync();
            TempData["Success"] = $"Đã chuyển dịch vụ '{dichVu.TenDichVu}' sang trạng thái {LayTenTrangThai(trangThaiMoi)}.";
            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id)
        {
            var dichVu = await _context.DichVus.FindAsync(id);
            if (dichVu != null)
            {
                _context.DichVus.Remove(dichVu);
                await _context.SaveChangesAsync();
                TempData["Success"] = "Đã xóa dịch vụ thành công!";
            }
            return RedirectToAction(nameof(Index));
        }

        private static void DongBoTrangThaiCu(DichVu dichVu)
        {
            dichVu.TrangThai = dichVu.TrangThaiDichVu == TrangThaiDichVu.HoatDong;
        }

        private static string LayTenTrangThai(TrangThaiDichVu status)
        {
            return status switch
            {
                TrangThaiDichVu.Nhap => "Nháp",
                TrangThaiDichVu.HoatDong => "Hoạt động",
                TrangThaiDichVu.Ngung => "Ngưng",
                _ => "Không xác định"
            };
        }

        private bool DichVuExists(int id)
        {
            return _context.DichVus.Any(e => e.Id == id);
        }
    }
}
