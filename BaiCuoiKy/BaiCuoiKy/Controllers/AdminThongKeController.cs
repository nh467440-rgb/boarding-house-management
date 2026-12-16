using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BaiCuoiKy.Controllers
{
    [Authorize(Roles = "Admin")]
    public class AdminThongKeController : Controller
    {
        // Thống kê doanh thu đã được gộp vào Dashboard để tránh trùng chức năng.
        public IActionResult Index()
        {
            return RedirectToAction("Dashboard", "Admin", new { section = "overview" });
        }
    }
}
