using BaiCuoiKy.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BaiCuoiKy.Controllers
{
    [Authorize(Roles = "Admin")]
    public class CategoryController : Controller
    {
        private readonly AppDbContext _context;

        public CategoryController(AppDbContext context)
        {
            _context = context;
        }

        // ==================== 1. HIỂN THỊ DANH SÁCH ADMIN ====================
        public async Task<IActionResult> Index()
        {
            var categories = await _context.Categories
                .OrderByDescending(c => c.Id)
                .ToListAsync();

            return View("~/Views/Admin/_Categories.cshtml", categories);
        }

        // ==================== HÀM QUAY LẠI TRANG CŨ ====================
        private IActionResult RedirectBackToCategoryPage()
        {
            var referer = Request.Headers["Referer"].ToString();

            if (!string.IsNullOrEmpty(referer))
            {
                return Redirect(referer);
            }

            return RedirectToAction("Dashboard", "Admin", new { section = "categories" });
        }

        // ==================== 2. THÊM DANH MỤC ====================
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AddCategory(string TenDanhMuc, string MoTa)
        {
            if (!string.IsNullOrWhiteSpace(TenDanhMuc))
            {
                var newCategory = new Category
                {
                    TenDanhMuc = TenDanhMuc.Trim(),
                    MoTa = MoTa,
                    TrangThai = true
                };

                _context.Categories.Add(newCategory);
                await _context.SaveChangesAsync();

                TempData["SuccessMessage"] = "Đã thêm danh mục mới thành công!";
            }
            else
            {
                TempData["ErrorMessage"] = "Tên danh mục không được để trống!";
            }

            return RedirectBackToCategoryPage();
        }

        // ==================== 3. CẬP NHẬT DANH MỤC ====================
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateCategory(int Id, string TenDanhMuc, string MoTa)
        {
            var category = await _context.Categories.FindAsync(Id);

            if (category == null)
            {
                TempData["ErrorMessage"] = "Không tìm thấy danh mục!";
                return RedirectBackToCategoryPage();
            }

            if (string.IsNullOrWhiteSpace(TenDanhMuc))
            {
                TempData["ErrorMessage"] = "Tên danh mục không được để trống!";
                return RedirectBackToCategoryPage();
            }

            category.TenDanhMuc = TenDanhMuc.Trim();
            category.MoTa = MoTa;

            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = "Cập nhật danh mục thành công!";
            return RedirectBackToCategoryPage();
        }

        // ==================== 4. ẨN / HIỆN DANH MỤC ====================
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ToggleStatus(int id)
        {
            var category = await _context.Categories.FindAsync(id);

            if (category == null)
            {
                TempData["ErrorMessage"] = "Không tìm thấy danh mục!";
                return RedirectBackToCategoryPage();
            }

            category.TrangThai = !category.TrangThai;
            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = category.TrangThai
                ? "Đã bật hiển thị danh mục!"
                : "Đã ẩn danh mục!";

            return RedirectBackToCategoryPage();
        }

        // ==================== 5. XÓA DANH MỤC ====================
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteCategory(int id)
        {
            var category = await _context.Categories.FindAsync(id);

            if (category == null)
            {
                TempData["ErrorMessage"] = "Không tìm thấy danh mục!";
                return RedirectBackToCategoryPage();
            }

            var hasRoom = await _context.Tros.AnyAsync(t => t.CategoryId == id);

            if (hasRoom)
            {
                TempData["ErrorMessage"] = "Không thể xóa danh mục vì đang có phòng trọ thuộc danh mục này!";
                return RedirectBackToCategoryPage();
            }

            _context.Categories.Remove(category);
            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = "Đã xóa danh mục thành công!";
            return RedirectBackToCategoryPage();
        }
    }
}