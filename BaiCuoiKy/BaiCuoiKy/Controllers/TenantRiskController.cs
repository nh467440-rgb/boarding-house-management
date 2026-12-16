using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using BaiCuoiKy.Models;
using BaiCuoiKy.Services;
using System.Text;

namespace BaiCuoiKy.Controllers
{
    [Route("Admin/[controller]")]
    public class TenantRiskController : Controller
    {
        private readonly AppDbContext _context;
        private readonly OllamaService _ollamaService;

        public TenantRiskController(AppDbContext context, OllamaService ollamaService)
        {
            _context = context;
            _ollamaService = ollamaService;
        }

        // GET: /Admin/TenantRisk
        [HttpGet("")]
        public async Task<IActionResult> Index()
        {
            ViewBag.ActiveSection = "tenant-risk";

            List<TenantRiskDto> tenants;
            try
            {
                // Truy vấn trực tiếp từ View tối ưu trong PostgreSQL
                tenants = await _context.Database
                    .SqlQueryRaw<TenantRiskDto>("SELECT * FROM v_tenant_risk_scoring ORDER BY \"DiemTinDung\" ASC")
                    .ToListAsync();
            }
            catch (Exception)
            {
                // Fallback tính toán dữ liệu trực tiếp nếu View PostgreSQL chưa được tạo
                var khachThues = await _context.KhachThues
                    .Include(k => k.Tro)
                    .Where(k => k.TrangThai == "DangThue")
                    .ToListAsync();

                tenants = new List<TenantRiskDto>();

                foreach (var k in khachThues)
                {
                    decimal tienCoc = k.TienCocDaThu;
                    decimal tongNo = await _context.HoaDons
                        .Where(h => h.TroId == k.TroId && (h.TrangThai == "ChuaThanhToan" || h.TrangThai == "QuaHan"))
                        .SumAsync(h => (decimal?)h.TongTien) ?? 0m;

                    int soLanTreHan = await _context.HoaDons
                        .CountAsync(h => h.TroId == k.TroId && h.TrangThai == "QuaHan");

                    int soLanBaoHong = await _context.YeuCauSuaChuas
                        .CountAsync(y => y.TroId == k.TroId);

                    decimal tyLeNoTrenCoc = tienCoc > 0 ? Math.Round((tongNo / tienCoc) * 100m, 1) : (tongNo > 0 ? 100m : 0m);

                    decimal diem = 100m;
                    if (tyLeNoTrenCoc > 100) diem -= 40;
                    else if (tyLeNoTrenCoc > 50) diem -= 20;

                    diem -= (soLanTreHan * 15);
                    diem -= (soLanBaoHong * 5);
                    if (diem < 0) diem = 0;

                    tenants.Add(new TenantRiskDto
                    {
                        KhachThueId = k.Id,
                        HoTen = k.HoTen,
                        SoDienThoai = k.SoDienThoai,
                        MaPhong = k.Tro?.MaPhong ?? "N/A",
                        TenPhong = k.Tro?.TieuDe ?? "N/A",
                        TienCoc = tienCoc,
                        TongNo = tongNo,
                        SoLanTreHan = soLanTreHan,
                        SoLanBaoHong = soLanBaoHong,
                        TyLeNoTrenCoc = tyLeNoTrenCoc,
                        DiemTinDung = diem
                    });
                }

                tenants = tenants.OrderBy(t => t.DiemTinDung).ToList();
            }

            return View(tenants);
        }

        // POST: /Admin/TenantRisk/AnalyzeWithAi
        [HttpPost("AnalyzeWithAi")]
        public async Task<IActionResult> AnalyzeWithAi([FromBody] TenantRiskDto tenant)
        {
            if (tenant == null)
            {
                return BadRequest(new { success = false, message = "Dữ liệu không hợp lệ." });
            }

            var systemPrompt = new StringBuilder();
            systemPrompt.AppendLine("BẠN LÀ CHUYÊN VIÊN PHÁP LÝ & THẨM ĐỊNH RỦI RO TÍN DỤNG HỆ THỐNG NHÀ TRỌ HOUSE88.");
            systemPrompt.AppendLine("QUY TẮC BẮT BUỘC:");
            systemPrompt.AppendLine("1. TRẢ LỜI 100% BẰNG TIẾNG VIỆT, ngắn gọn, súc tích, mang tính nghiệp vụ quản trị nhà trọ.");
            systemPrompt.AppendLine("2. Phân tích rõ khả năng thất thoát dòng tiền (bùng cọc).");
            systemPrompt.AppendLine("3. Đưa ra khuyến nghị xử lý hợp đồng cụ thể: Nhắc nhở, chuẩn bị cấn trừ cọc hay gia hạn ưu đãi.");

            var userQuery = $@"
Dữ liệu thẩm định khách thuê trích xuất từ PostgreSQL:
- Họ tên: {tenant.HoTen} (Phòng: {tenant.MaPhong})
- Tiền cọc giữ chân: {tenant.TienCoc:N0}đ
- Tổng nợ chưa trả: {tenant.TongNo:N0}đ
- Tỷ lệ Nợ/Cọc: {tenant.TyLeNoTrenCoc}%
- Số lần quá hạn: {tenant.SoLanTreHan} lần
- Số lần báo hỏng phòng: {tenant.SoLanBaoHong} lần
- Điểm tín dụng hệ thống tính: {tenant.DiemTinDung}/100 (Xếp Hạng: {tenant.HangRuiRo})

Hãy đưa ra nhận định thẩm định rủi ro và các bước hành động cụ thể cho ban quản lý nhà trọ.";

            var history = new List<(string Sender, string Content)>
            {
                ("user", userQuery)
            };

            try
            {
                string aiReply = await _ollamaService.GenerateReplyAsync(history, systemPrompt.ToString());
                return Json(new { success = true, reply = aiReply });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = "Lỗi khi gọi AI: " + ex.Message });
            }
        }
    }
}
