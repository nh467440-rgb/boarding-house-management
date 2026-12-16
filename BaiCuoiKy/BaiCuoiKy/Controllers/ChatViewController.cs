using Microsoft.AspNetCore.Mvc;

namespace BaiCuoiKy.Controllers
{
    public class ChatViewController : Controller
    {
        // Đường dẫn truy cập sẽ là: https://localhost:<port>/ChatView
        [HttpGet]
        public IActionResult Index()
        {
            return View();
        }
    }
}
