using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using BaiCuoiKy.Models;
using BaiCuoiKy.Services;

namespace BaiCuoiKy.Controllers
{
    public record ChatInputDto(int? ConversationId, string Message);
    public record ChatOutputDto(int ConversationId, string Reply);

    [ApiController]
    [Route("api/[controller]")]
    public class AiChatController : ControllerBase
    {
        private readonly AppDbContext _context;
        private readonly OllamaService _ollamaService;

        public AiChatController(
            AppDbContext context,
            OllamaService ollamaService)
        {
            _context = context;
            _ollamaService = ollamaService;
        }

        [HttpPost("send")]
        public async Task<IActionResult> SendMessage([FromBody] ChatInputDto dto)
        {
            if (dto == null || string.IsNullOrWhiteSpace(dto.Message))
            {
                return BadRequest(new
                {
                    message = "Tin nhắn không được để trống."
                });
            }

            try
            {
                // 1. Tạo hoặc lấy cuộc hội thoại.
                Conversation? conversation;

                if (dto.ConversationId == null || dto.ConversationId <= 0)
                {
                    var titlePreview = dto.Message.Length > 30
                        ? dto.Message[..30] + "..."
                        : dto.Message;

                    conversation = new Conversation
                    {
                        Title = titlePreview,
                        CreatedAt = DateTime.UtcNow
                    };

                    _context.Conversations.Add(conversation);
                    await _context.SaveChangesAsync();
                }
                else
                {
                    conversation = await _context.Conversations.FindAsync(dto.ConversationId);

                    if (conversation == null)
                    {
                        return NotFound(new
                        {
                            message = "Không tìm thấy cuộc hội thoại."
                        });
                    }
                }

                // 2. Lưu câu hỏi của quản trị viên.
                var userMsg = new Message
                {
                    ConversationId = conversation.Id,
                    Sender = "user",
                    Content = dto.Message.Trim(),
                    CreatedAt = DateTime.UtcNow
                };

                _context.Messages.Add(userMsg);
                await _context.SaveChangesAsync();

                // 3. Tổng hợp dữ liệu thực tế chuyên sâu từ TẤT CẢ các bảng PostgreSQL làm ngữ cảnh.
                string systemContext = await GetDatabaseSummaryContextAsync();

                // 4. Lấy 10 tin nhắn gần nhất để AI hiểu ngữ cảnh trao đổi.
                var dbMessages = await _context.Messages
                    .Where(m => m.ConversationId == conversation.Id)
                    .OrderByDescending(m => m.Id)
                    .Take(10)
                    .ToListAsync();

                var history = dbMessages
                    .OrderBy(m => m.Id)
                    .Select(m => (m.Sender, m.Content))
                    .ToList();

                // 5. Gọi Ollama AI (qwen2.5:3b) với ngữ cảnh dữ liệu thực tế.
                string aiReply;
                try
                {
                    aiReply = await _ollamaService.GenerateReplyAsync(history, systemContext);
                }
                catch (Exception ex)
                {
                    aiReply = $"⚠️ [LỖI KẾT NỐI OLLAMA]: {ex.Message}\n\n*(Vui lòng đảm bảo ứng dụng Ollama và mô hình qwen2.5:3b đang chạy ngầm trên máy)*";
                }

                // 6. Lưu câu trả lời của AI vào database.
                await SaveAssistantMessageAsync(conversation.Id, aiReply);

                return Ok(new ChatOutputDto(conversation.Id, aiReply));
            }
            catch (DbUpdateException)
            {
                return StatusCode(500, new
                {
                    message = "Không thể lưu dữ liệu hội thoại vào database. Vui lòng kiểm tra kết nối cơ sở dữ liệu."
                });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new
                {
                    message = "Đã xảy ra lỗi khi xử lý tin nhắn: " + ex.Message
                });
            }
        }

        // =========================================================================
        // TỔNG HỢP DỮ LIỆU THỰC TẾ & CHỈ SỐ KINH DOANH CHO OLLAMA AI
        // =========================================================================
        private async Task<string> GetDatabaseSummaryContextAsync()
        {
            var sb = new StringBuilder();
            int currentMonth = DateTime.Now.Month;
            int currentYear = DateTime.Now.Year;
            int prevMonth = currentMonth == 1 ? 12 : currentMonth - 1;
            int prevYear = currentMonth == 1 ? currentYear - 1 : currentYear;

            sb.AppendLine("BẠN LÀ TRỢ LÝ AI PHÂN TÍCH & QUẢN TRỊ KINH DOANH HỆ THỐNG NHÀ TRỌ HOUSE88.");
            sb.AppendLine("DƯỚI ĐÂY LÀ TOÀN BỘ DỮ LIỆU THỰC TẾ TRÍCH XUẤT TỪ CƠ SỞ DỮ LIỆU POSTGRESQL (Thời điểm: " + DateTime.Now.ToString("dd/MM/yyyy HH:mm") + "):");
            sb.AppendLine("---");

            try
            {
                // 0. TÀI KHOẢN HỆ THỐNG (Tự động nhận diện bảng User/TaiKhoan trong database)
                try
                {
                    var conn = _context.Database.GetDbConnection();
                    if (conn.State != System.Data.ConnectionState.Open)
                    {
                        await conn.OpenAsync();
                    }

                    using var cmd = conn.CreateCommand();
                    cmd.CommandText = @"
                        SELECT table_name 
                        FROM information_schema.tables 
                        WHERE table_schema = 'public' 
                          AND LOWER(table_name) IN ('taikhoans', 'taikhoan', 'users', 'user', 'aspnetusers', 'nguoidungs', 'nguoidung', 'accounts', 'account')
                        LIMIT 1;
                    ";
                    var tableNameObj = await cmd.ExecuteScalarAsync();
                    if (tableNameObj != null && tableNameObj != DBNull.Value)
                    {
                        string tableName = tableNameObj.ToString()!;
                        cmd.CommandText = $"SELECT COUNT(*) FROM \"{tableName}\"";
                        var totalAccounts = Convert.ToInt32(await cmd.ExecuteScalarAsync());
                        sb.AppendLine($"[0. TÀI KHOẢN HỆ THỐNG]: Có tổng cộng {totalAccounts} tài khoản đã đăng ký và đang hoạt động trên hệ thống.");
                    }
                    else
                    {
                        var totalTenantsCount = await _context.KhachThues.CountAsync();
                        sb.AppendLine($"[0. TÀI KHOẢN HỆ THỐNG]: Hệ thống hiện quản lý {totalTenantsCount} hồ sơ khách thuê và tài khoản quản trị.");
                    }
                }
                catch
                {
                    var totalTenantsCount = await _context.KhachThues.CountAsync();
                    sb.AppendLine($"[0. TÀI KHOẢN HỆ THỐNG]: Hệ thống hiện quản lý {totalTenantsCount} hồ sơ khách thuê.");
                }

                // 1. TÀI CHÍNH & LỊCH SỬ DOANH THU 12 THÁNG TRONG NĂM
                var monthlyRevenues = await _context.HoaDons
                    .Where(h => h.TrangThai == "DaThanhToan" && h.Nam == currentYear)
                    .GroupBy(h => h.Thang)
                    .Select(g => new
                    {
                        Thang = g.Key,
                        TongTien = g.Sum(x => (decimal?)x.TongTien) ?? 0m,
                        SoLuong = g.Count()
                    })
                    .ToListAsync();

                var paidThisMonth = monthlyRevenues.FirstOrDefault(x => x.Thang == currentMonth)?.TongTien ?? 0m;
                var paidPrevMonth = monthlyRevenues.FirstOrDefault(x => x.Thang == prevMonth)?.TongTien ?? 0m;

                var unpaidInvoices = await _context.HoaDons
                    .Include(h => h.Tro)
                    .Include(h => h.HopDong).ThenInclude(hd => hd.KhachThue)
                    .Where(h => h.TrangThai == "QuaHan" || h.TrangThai == "ChuaThanhToan")
                    .OrderByDescending(h => h.TrangThai == "QuaHan" ? 1 : 0)
                    .ThenByDescending(h => h.TongTien)
                    .ToListAsync();

                decimal totalUnpaidAmount = unpaidInvoices.Sum(h => h.TongTien);
                var overdueInvoices = unpaidInvoices.Where(h => h.TrangThai == "QuaHan").ToList();

                sb.AppendLine($"\n[1. TÀI CHÍNH & LỊCH SỬ DOANH THU NĂM {currentYear}]:");
                sb.AppendLine($"- Doanh thu đã thu tháng hiện tại ({currentMonth}/{currentYear}): {paidThisMonth:N0}đ.");
                sb.AppendLine($"- Doanh thu đã thu tháng trước ({prevMonth}/{prevYear}): {paidPrevMonth:N0}đ.");
                sb.AppendLine($"- Bảng chi tiết doanh thu thực thu các tháng trong năm {currentYear}:");
                for (int m = 1; m <= 12; m++)
                {
                    var item = monthlyRevenues.FirstOrDefault(x => x.Thang == m);
                    decimal val = item?.TongTien ?? 0m;
                    int count = item?.SoLuong ?? 0;
                    sb.AppendLine($"  + Tháng {m}/{currentYear}: {val:N0}đ ({count} hóa đơn đã thu)");
                }

                sb.AppendLine($"- Tổng công nợ tồn đọng chưa thu: {totalUnpaidAmount:N0}đ ({unpaidInvoices.Count} hóa đơn, trong đó có {overdueInvoices.Count} hóa đơn QUÁ HẠN).");

                if (unpaidInvoices.Any())
                {
                    sb.AppendLine("Danh sách các khoản nợ cụ thể cần xử lý:");
                    foreach (var inv in unpaidInvoices.Take(10))
                    {
                        string room = inv.Tro != null ? inv.Tro.MaPhong : "N/A";
                        string tenant = inv.HopDong?.KhachThue?.HoTen ?? "N/A";
                        string phone = inv.HopDong?.KhachThue?.SoDienThoai ?? "N/A";
                        sb.AppendLine($"  + Phòng {room} (Khách: {tenant}, SĐT: {phone}): Nợ {inv.TongTien:N0}đ (Tháng {inv.Thang}/{inv.Nam}, Trạng thái: {inv.TrangThai})");
                    }
                }

                // 2. PHÒNG TRỌ & TỶ LỆ LẤP ĐẦY
                var totalRooms = await _context.Tros.CountAsync(t => !t.IsDeleted);
                var emptyRooms = await _context.Tros
                    .Include(t => t.Category)
                    .Where(t => !t.IsDeleted && t.TrangThai == TrangThaiPhong.DangTrong)
                    .OrderBy(t => t.MaPhong)
                    .ToListAsync();

                var occupiedRoomsCount = await _context.Tros.CountAsync(t => !t.IsDeleted && t.TrangThai == TrangThaiPhong.DaChoThue);
                var processingRoomsCount = await _context.Tros.CountAsync(t => !t.IsDeleted && t.TrangThai == TrangThaiPhong.DangXuLy);
                double occupancyRate = totalRooms > 0 ? ((double)occupiedRoomsCount / totalRooms) * 100 : 0;

                sb.AppendLine($"\n[2. PHÒNG TRỌ & KHAI THÁC]:");
                sb.AppendLine($"- Tổng số phòng: {totalRooms} phòng.");
                sb.AppendLine($"- Đang cho thuê: {occupiedRoomsCount} phòng.");
                sb.AppendLine($"- Đang trống: {emptyRooms.Count} phòng.");
                sb.AppendLine($"- Đang trong tình trạng xử lý / sửa chữa / bảo trì: {processingRoomsCount} phòng.");
                sb.AppendLine($"- Tỷ lệ lấp đầy phòng: {occupancyRate:F1}%.");

                if (emptyRooms.Any())
                {
                    sb.AppendLine("Danh sách phòng đang trống:");
                    foreach (var r in emptyRooms)
                    {
                        sb.AppendLine($"  + Phòng {r.MaPhong} ({r.TieuDe}): Giá {r.Gia:N0}đ/tháng, Cọc {r.TienCoc:N0}đ, {r.DienTich}m²");
                    }
                }

                // 3. KHÁCH THUÊ & HỢP ĐỒNG
                var tenants = await _context.KhachThues
                    .Include(k => k.Tro)
                    .Where(k => k.TrangThai == "DangThue")
                    .OrderBy(k => k.Tro != null ? k.Tro.MaPhong : "")
                    .ToListAsync();

                var expiringContracts = await _context.HopDongs
                    .Include(h => h.Tro).Include(h => h.KhachThue)
                    .Where(h => h.TrangThai == "DangHieuLuc" && h.NgayKetThuc != null && h.NgayKetThuc <= DateTime.Now.AddDays(30))
                    .OrderBy(h => h.NgayKetThuc)
                    .ToListAsync();

                sb.AppendLine($"\n[3. KHÁCH THUÊ & HỢP ĐỒNG]:");
                sb.AppendLine($"- Đang có {tenants.Count} khách thuê đang cư trú.");
                sb.AppendLine($"- Có {expiringContracts.Count} hợp đồng sắp hết hạn trong vòng 30 ngày tới.");
                if (expiringContracts.Any())
                {
                    foreach (var c in expiringContracts)
                    {
                        sb.AppendLine($"  + HĐ {c.SoHopDong}: Phòng {c.Tro?.MaPhong}, Khách {c.KhachThue?.HoTen}, Hết hạn {c.NgayKetThuc:dd/MM/yyyy}");
                    }
                }

                // 4. SỰ CỐ & SỬA CHỮA
                var pendingRepairs = await _context.YeuCauSuaChuas
                    .Include(y => y.Tro)
                    .Where(y => y.TrangThai == "Moi" || y.TrangThai == "DaTiepNhan")
                    .ToListAsync();

                sb.AppendLine($"\n[4. SỰ CỐ SỬA CHỮA]: Có {pendingRepairs.Count} yêu cầu sự cố đang chờ xử lý.");

                // 5. DỊCH VỤ
                var services = await _context.DichVus.Where(d => d.TrangThai).ToListAsync();
                sb.AppendLine("\n[5. BẢNG GIÁ DỊCH VỤ HIỆN HÀNH]:");
                foreach (var s in services)
                {
                    sb.AppendLine($"  + {s.TenDichVu}: {s.DonGia:N0}đ/{s.DonViTinh}");
                }
            }
            catch (Exception ex)
            {
                sb.AppendLine($"[Cảnh báo dữ liệu]: {ex.Message}");
            }

            sb.AppendLine("\n---");
            sb.AppendLine("QUY TẮC PHẢN HỒI BẮT BUỘC DÀNH CHO BẠN:");
            sb.AppendLine("1. BẮT BUỘC 100% TRẢ LỜI BẰNG TIẾNG VIỆT TRONG MỌI TRƯỜNG HỢP. TUYỆT ĐỐI KHÔNG SỬ DỤNG TIẾNG ANH.");
            sb.AppendLine("2. Luôn dựa trực tiếp vào số liệu thực tế được cung cấp ở trên để trả lời rõ ràng, chính xác.");
            sb.AppendLine("3. Nếu người dùng hỏi một dữ liệu không xuất hiện ở trên, hãy trả lời lịch sự bằng tiếng Việt rằng hệ thống hiện chưa ghi nhận thông tin đó.");
            sb.AppendLine("4. Khi phân tích doanh thu hoặc công nợ: Trình bày số liệu cụ thể, nêu lý do và đưa ra giải pháp đề xuất.");

            return sb.ToString();
        }

        // =========================================================================
        // ĐỘNG CƠ PHÂN TÍCH DỮ LIỆU DỰ PHÒNG TỪ POSTGRESQL (KHI KHÔNG CÓ AI)
        // =========================================================================
        private async Task<string> ExecuteDirectDataAnalyticsAsync(string userMessage)
        {
            string norm = NormalizeText(userMessage);

            var allRooms = await _context.Tros
                .Include(t => t.Category)
                .Where(t => !t.IsDeleted)
                .ToListAsync();

            Tro? targetRoom = null;
            foreach (var r in allRooms)
            {
                if (string.IsNullOrWhiteSpace(r.MaPhong)) continue;
                string maNorm = NormalizeText(r.MaPhong);

                if (norm.Contains("phong " + maNorm) ||
                    norm.Contains("p" + maNorm) ||
                    norm.Contains("p." + maNorm) ||
                    norm.Contains(" " + maNorm + " ") ||
                    norm.EndsWith(" " + maNorm) ||
                    norm.StartsWith(maNorm + " ") ||
                    norm == maNorm)
                {
                    targetRoom = r;
                    break;
                }
            }

            if (targetRoom != null)
            {
                return await AnswerSpecificRoomAsync(targetRoom);
            }

            if (norm.Contains("doanh thu") ||
                (norm.Contains("thang nay") && (norm.Contains("thap hon") || norm.Contains("cao hon") || norm.Contains("so voi") || norm.Contains("giam") || norm.Contains("tang"))) ||
                (norm.Contains("vi sao") && norm.Contains("tien")))
            {
                return await AnalyzeRevenueComparisonAsync();
            }

            if (norm.Contains("uu tien") || norm.Contains("khoan no") || norm.Contains("no") ||
                norm.Contains("chua thanh toan") || norm.Contains("qua han") || norm.Contains("chua tra") ||
                norm.Contains("chua dong tien") || norm.Contains("tong no"))
            {
                return await AnalyzePriorityDebtsAsync();
            }

            if (norm.Contains("tinh hinh kinh doanh") || norm.Contains("hieu qua kinh doanh") ||
                norm.Contains("hoat dong ra sao") || norm.Contains("suc khoe kinh doanh") ||
                norm.Contains("thong ke") || norm.Contains("tong quan") || norm.Contains("bao cao"))
            {
                return await AnalyzeBusinessHealthAsync();
            }

            bool isAskEmptyRoom =
                norm.Contains("phong trong") ||
                norm.Contains("con phong") ||
                norm.Contains("phong nao trong") ||
                norm.Contains("tim phong");

            bool isAskAllRooms =
                norm.Contains("danh sach phong") ||
                norm.Contains("tat ca phong") ||
                norm.Contains("co bao nhieu phong") ||
                norm.Contains("tong so phong") ||
                norm.Contains("xem phong");

            if (isAskEmptyRoom || isAskAllRooms)
            {
                return AnalyzeRoomOccupancy(allRooms, isAskEmptyRoom);
            }

            if (norm.Contains("ai dang thue") || norm.Contains("ai thue") || norm.Contains("ai o") ||
                norm.Contains("khach thue") || norm.Contains("danh sach khach") || norm.Contains("nguoi thue") ||
                norm.Contains("khach dang o") || norm.Contains("thong tin khach") ||
                norm.Contains("so dien thoai khach") || norm.Contains("sdt khach"))
            {
                return await AnalyzeTenantsAsync();
            }

            if (norm.Contains("hop dong") || norm.Contains("het han") || norm.Contains("gia han"))
            {
                return await AnalyzeContractsAsync();
            }

            if (norm.Contains("sua chua") || norm.Contains("bao hong") || norm.Contains("hu hong") || norm.Contains("su co"))
            {
                return await AnalyzeRepairsAsync();
            }

            if (norm.Contains("dich vu") || norm.Contains("dien") || norm.Contains("nuoc") ||
                norm.Contains("wifi") || norm.Contains("mang") || norm.Contains("rac") || norm.Contains("gui xe"))
            {
                return await AnalyzeServicesAsync();
            }

            return await AnalyzeBusinessHealthAsync();
        }

        private async Task<string> AnalyzeRevenueComparisonAsync()
        {
            int currentMonth = DateTime.Now.Month;
            int currentYear = DateTime.Now.Year;
            int prevMonth = currentMonth == 1 ? 12 : currentMonth - 1;
            int prevYear = currentMonth == 1 ? currentYear - 1 : currentYear;

            var paidThisMonth = await _context.HoaDons
                .Where(h => h.TrangThai == "DaThanhToan" && h.Thang == currentMonth && h.Nam == currentYear)
                .ToListAsync();

            var paidPrevMonth = await _context.HoaDons
                .Where(h => h.TrangThai == "DaThanhToan" && h.Thang == prevMonth && h.Nam == prevYear)
                .ToListAsync();

            var unpaidThisMonth = await _context.HoaDons
                .Include(h => h.Tro)
                .Where(h => (h.TrangThai == "ChuaThanhToan" || h.TrangThai == "QuaHan") && h.Thang == currentMonth && h.Nam == currentYear)
                .ToListAsync();

            var pendingThisMonth = await _context.HoaDons
                .Where(h => h.TrangThai == "ChoXacNhan" && h.Thang == currentMonth && h.Nam == currentYear)
                .ToListAsync();

            decimal totalPaidThisMonth = paidThisMonth.Sum(h => h.TongTien);
            decimal totalPaidPrevMonth = paidPrevMonth.Sum(h => h.TongTien);
            decimal totalUnpaidThisMonth = unpaidThisMonth.Sum(h => h.TongTien);
            decimal totalPendingThisMonth = pendingThisMonth.Sum(h => h.TongTien);
            decimal diffAmount = totalPaidThisMonth - totalPaidPrevMonth;

            var sb = new StringBuilder();
            sb.AppendLine($"📊 **PHÂN TÍCH SO SÁNH DOANH THU (DỮ LIỆU POSTGRESQL):**\n");
            sb.AppendLine($"• **Doanh thu thực thu Tháng {currentMonth}/{currentYear}**: **{totalPaidThisMonth:N0}đ** ({paidThisMonth.Count} hóa đơn đã thanh toán)");
            sb.AppendLine($"• **Doanh thu thực thu Tháng {prevMonth}/{prevYear}**: **{totalPaidPrevMonth:N0}đ** ({paidPrevMonth.Count} hóa đơn đã thanh toán)");

            if (totalPaidPrevMonth > 0)
            {
                double diffPercent = (double)((totalPaidThisMonth - totalPaidPrevMonth) / totalPaidPrevMonth) * 100;
                string trend = diffAmount >= 0 ? "📈 TĂNG" : "📉 GIẢM";
                sb.AppendLine($"• **Chênh lệch**: **{trend} {Math.Abs(diffAmount):N0}đ** ({diffPercent:F1}%)\n");
            }
            else
            {
                sb.AppendLine($"• **Chênh lệch**: Tháng trước hệ thống chưa có dữ liệu thanh toán.\n");
            }

            sb.AppendLine("🔍 **PHÂN TÍCH NGUYÊN NHÂN TỪ CƠ SỞ DỮ LIỆU:**");

            if (diffAmount <= 0)
            {
                if (totalUnpaidThisMonth > 0)
                {
                    sb.AppendLine($"1. **Công nợ chưa thu hồi trong tháng**: Có **{unpaidThisMonth.Count} phòng chưa thanh toán** với tổng số nợ **{totalUnpaidThisMonth:N0}đ**.");
                    sb.AppendLine($"   -> Đây là lý do chính khiến doanh thu thực thu tháng này thấp. Nếu thu hồi đủ số nợ này, tổng doanh thu thực tế sẽ đạt **{(totalPaidThisMonth + totalUnpaidThisMonth):N0}đ**.");
                    sb.AppendLine("   -> Các phòng đang nợ: " + string.Join(", ", unpaidThisMonth.Select(h => "Phòng " + (h.Tro != null ? h.Tro.MaPhong : "N/A") + $" ({h.TongTien:N0}đ)")));
                }
                else
                {
                    sb.AppendLine("1. **Chưa có hóa đơn phát sinh thu**: Hệ thống chưa ghi nhận các lượt thanh toán thành công trong tháng.");
                }

                if (totalPendingThisMonth > 0)
                {
                    sb.AppendLine($"2. **Thanh toán chờ duyệt**: Có **{pendingThisMonth.Count} hóa đơn ({totalPendingThisMonth:N0}đ)** khách đã chuyển khoản đang chờ quản lý xác nhận.");
                }

                var emptyRoomsCount = await _context.Tros.CountAsync(t => !t.IsDeleted && t.TrangThai == TrangThaiPhong.DangTrong);
                if (emptyRoomsCount > 0)
                {
                    sb.AppendLine($"3. **Tác động từ phòng trống**: Có **{emptyRoomsCount} phòng đang trống** không tạo ra doanh thu.");
                }
            }
            else
            {
                sb.AppendLine($"• Doanh thu thực thu tháng này tăng trưởng tốt (+{diffAmount:N0}đ) nhờ tỷ lệ thanh toán đúng hạn cao.");
                if (totalUnpaidThisMonth > 0)
                {
                    sb.AppendLine($"• Lưu ý: Vẫn còn **{totalUnpaidThisMonth:N0}đ** tiền phòng chưa thu ({unpaidThisMonth.Count} hóa đơn cần tiếp tục đôn đốc).");
                }
            }

            sb.AppendLine("\n💡 **KHUYẾN NGHỊ HÀNH ĐỘNG:**");
            if (unpaidThisMonth.Any())
            {
                sb.AppendLine("• Gửi thông báo nhắc tiền phòng ngay cho các phòng: " + string.Join(", ", unpaidThisMonth.Select(h => "Phòng " + (h.Tro != null ? h.Tro.MaPhong : "N/A"))));
            }
            if (totalPendingThisMonth > 0)
            {
                sb.AppendLine("• Vào mục Quản lý Hóa đơn duyệt gấp các khoản thanh toán chờ xác nhận.");
            }

            return sb.ToString();
        }

        private async Task<string> AnalyzePriorityDebtsAsync()
        {
            var unpaidInvoices = await _context.HoaDons
                .Include(h => h.Tro)
                .Include(h => h.HopDong).ThenInclude(hd => hd.KhachThue)
                .Where(h => h.TrangThai == "QuaHan" || h.TrangThai == "ChuaThanhToan")
                .OrderByDescending(h => h.TrangThai == "QuaHan" ? 1 : 0)
                .ThenByDescending(h => h.TongTien)
                .ToListAsync();

            if (!unpaidInvoices.Any())
            {
                return "🎉 **BÁO CÁO CÔNG NỢ (DỮ LIỆU POSTGRESQL):**\n" +
                       "Hiện tại hệ thống không ghi nhận bất kỳ khoản nợ nào (Tất cả hóa đơn đã được thanh toán đầy đủ).";
            }

            decimal totalDebt = unpaidInvoices.Sum(h => h.TongTien);
            var overdueInvoices = unpaidInvoices.Where(h => h.TrangThai == "QuaHan").ToList();
            var pendingInvoices = unpaidInvoices.Where(h => h.TrangThai == "ChuaThanhToan").ToList();

            var sb = new StringBuilder();
            sb.AppendLine("⚠️ **BÁO CÁO PHÂN TÍCH CÔNG NỢ & THỨ TỰ ƯU TIÊN XỬ LÝ (POSTGRESQL):**\n");
            sb.AppendLine($"• **Tổng công nợ cần thu hồi**: **{totalDebt:N0}đ** ({unpaidInvoices.Count} hóa đơn)");
            sb.AppendLine($"• **Khoản nợ QUÁ HẠN (Mức độ nguy hiểm cao)**: **{overdueInvoices.Sum(i => i.TongTien):N0}đ** ({overdueInvoices.Count} hóa đơn)");
            sb.AppendLine($"• **Khoản nợ trong hạn**: **{pendingInvoices.Sum(i => i.TongTien):N0}đ** ({pendingInvoices.Count} hóa đơn)\n");

            sb.AppendLine("🎯 **DANH SÁCH XẾP HẠNG ƯU TIÊN THU NỢ:**\n");

            int rank = 1;

            foreach (var inv in overdueInvoices)
            {
                string room = inv.Tro != null ? inv.Tro.MaPhong : "N/A";
                string tenantName = inv.HopDong?.KhachThue?.HoTen ?? "Khách chưa gán HĐ";
                string phone = inv.HopDong?.KhachThue?.SoDienThoai ?? "N/A";

                sb.AppendLine($"🔥 **ƯU TIÊN {rank} [QUÁ HẠN NGUY HIỂM] - Phòng {room}**");
                sb.AppendLine($"   • Khách thuê: **{tenantName}** (SĐT: `{phone}`)");
                sb.AppendLine($"   • Số tiền nợ: **{inv.TongTien:N0}đ** (Hóa đơn Tháng {inv.Thang}/{inv.Nam})");
                sb.AppendLine($"   • Lý do: Hóa đơn đã quá hạn thanh toán. Cần liên hệ trực tiếp hoặc chuẩn bị phương án cấn trừ cọc.");
                rank++;
            }

            foreach (var inv in pendingInvoices.Take(5))
            {
                string room = inv.Tro != null ? inv.Tro.MaPhong : "N/A";
                string tenantName = inv.HopDong?.KhachThue?.HoTen ?? "Khách chưa gán HĐ";
                string phone = inv.HopDong?.KhachThue?.SoDienThoai ?? "N/A";

                sb.AppendLine($"⚡ **ƯU TIÊN {rank} [Số tiền lớn] - Phòng {room}**");
                sb.AppendLine($"   • Khách thuê: **{tenantName}** (SĐT: `{phone}`)");
                sb.AppendLine($"   • Số tiền nợ: **{inv.TongTien:N0}đ** (Hóa đơn Tháng {inv.Thang}/{inv.Nam})");
                sb.AppendLine($"   • Lý do: Số nợ lớn, cần gửi thông báo nhắc nhở sớm để tránh phát sinh quá hạn.");
                rank++;
            }

            sb.AppendLine("\n💡 **HÀNH ĐỘNG ĐỀ XUẤT:**");
            sb.AppendLine("1. Gọi điện thoại hoặc gửi tin nhắn thông báo ngay cho các phòng thuộc nhóm Ưu tiên Khẩn cấp.");
            sb.AppendLine("2. Đối với các hóa đơn quá hạn trên 15 ngày, kiểm tra tiền cọc trong hợp đồng để chuẩn bị biên bản cấn trừ nợ.");

            return sb.ToString();
        }

        private async Task<string> AnalyzeBusinessHealthAsync()
        {
            int currentMonth = DateTime.Now.Month;
            int currentYear = DateTime.Now.Year;

            var totalRooms = await _context.Tros.CountAsync(t => !t.IsDeleted);
            var emptyRooms = await _context.Tros.CountAsync(t => !t.IsDeleted && t.TrangThai == TrangThaiPhong.DangTrong);
            var occupiedRooms = await _context.Tros.CountAsync(t => !t.IsDeleted && t.TrangThai == TrangThaiPhong.DaChoThue);
            var processingRooms = await _context.Tros.CountAsync(t => !t.IsDeleted && t.TrangThai == TrangThaiPhong.DangXuLy);

            var totalTenants = await _context.KhachThues.CountAsync(k => k.TrangThai == "DangThue");
            var activeContracts = await _context.HopDongs.CountAsync(h => h.TrangThai == "DangHieuLuc");

            var paidThisMonth = await _context.HoaDons
                .Where(h => h.TrangThai == "DaThanhToan" && h.Thang == currentMonth && h.Nam == currentYear)
                .SumAsync(h => (decimal?)h.TongTien) ?? 0m;

            var totalUnpaid = await _context.HoaDons
                .Where(h => h.TrangThai == "ChuaThanhToan" || h.TrangThai == "QuaHan")
                .SumAsync(h => (decimal?)h.TongTien) ?? 0m;

            var unpaidCount = await _context.HoaDons
                .CountAsync(h => h.TrangThai == "ChuaThanhToan" || h.TrangThai == "QuaHan");

            var pendingRepairs = await _context.YeuCauSuaChuas
                .CountAsync(y => y.TrangThai == "Moi" || y.TrangThai == "DaTiepNhan");

            var expiringContracts = await _context.HopDongs
                .CountAsync(h => h.TrangThai == "DangHieuLuc" && h.NgayKetThuc != null && h.NgayKetThuc <= DateTime.Now.AddDays(30));

            double occupancyRate = totalRooms > 0 ? ((double)occupiedRooms / totalRooms) * 100 : 0;
            decimal expectedRevenue = paidThisMonth + totalUnpaid;
            double collectionRate = expectedRevenue > 0 ? (double)(paidThisMonth / expectedRevenue) * 100 : 0;

            var sb = new StringBuilder();
            sb.AppendLine("🏢 **BÁO CÁO TÌNH HÌNH KINH DOANH NHÀ TRỌ HOUSE88 (POSTGRESQL):**\n");

            sb.AppendLine("📌 **1. TỶ LỆ LẤP ĐẦY & KHAI THÁC PHÒNG:**");
            sb.AppendLine($"• Tổng số phòng: **{totalRooms} phòng**");
            sb.AppendLine($"• Đang cho thuê: **{occupiedRooms} phòng** | Đang trống: **{emptyRooms} phòng** | Đang sửa: **{processingRooms} phòng**");
            sb.AppendLine($"• **Tỷ lệ lấp đầy (Occupancy Rate)**: **{occupancyRate:F1}%** " + (occupancyRate >= 80 ? "(🟢 Hiệu suất cao)" : occupancyRate >= 50 ? "(🟡 Trung bình)" : "(🔴 Cần cải thiện)"));

            sb.AppendLine("\n📌 **2. TÀI CHÍNH & THU HỒI DÒNG TIỀN:**");
            sb.AppendLine($"• Doanh thu thực thu Tháng {currentMonth}/{currentYear}: **{paidThisMonth:N0}đ**");
            sb.AppendLine($"• Công nợ chưa thu hồi: **{totalUnpaid:N0}đ** ({unpaidCount} hóa đơn)");
            sb.AppendLine($"• **Tỷ lệ thu hồi nợ**: **{collectionRate:F1}%**");

            sb.AppendLine("\n📌 **3. KHÁCH THUÊ & HỢP ĐỒNG:**");
            sb.AppendLine($"• Khách đang thuê: **{totalTenants} người** (trong **{activeContracts} hợp đồng** đang hiệu lực)");
            sb.AppendLine($"• Hợp đồng sắp hết hạn (30 ngày tới): **{expiringContracts} hợp đồng** " + (expiringContracts > 0 ? "(⚠️ Cần liên hệ gia hạn)" : "(✅ Ổn định)"));

            sb.AppendLine("\n📌 **4. VẬN HÀNH & KỸ THUẬT:**");
            sb.AppendLine($"• Sự cố sửa chữa đang xử lý: **{pendingRepairs} yêu cầu** " + (pendingRepairs > 0 ? "(⚠️ Cần xử lý)" : "(✅ Không có sự cố tồn đọng)"));

            sb.AppendLine("\n🎯 **ĐÁNH GIÁ CHUNG & HÀNH ĐỘNG TRỌNG TÂM:**");
            if (emptyRooms > 0)
            {
                sb.AppendLine($"• 💡 **Tối ưu phòng trống**: Đang có {emptyRooms} phòng trống cần đẩy mạnh đăng tin tìm khách.");
            }
            if (totalUnpaid > 0)
            {
                sb.AppendLine($"• 💡 **Thu hồi nợ**: Cần đôn đốc thu {totalUnpaid:N0}đ công nợ chưa trả.");
            }
            if (expiringContracts > 0)
            {
                sb.AppendLine($"• 💡 **Giữ chân khách**: Liên hệ {expiringContracts} khách có hợp đồng sắp hết hạn để tái ký.");
            }
            if (emptyRooms == 0 && totalUnpaid == 0 && pendingRepairs == 0)
            {
                sb.AppendLine("• 🎉 **Hệ thống đang vận hành rất tốt**: 100% phòng kín, không có nợ đọng, không có sự cố hư hỏng.");
            }

            return sb.ToString();
        }

        private static string AnalyzeRoomOccupancy(List<Tro> allRooms, bool isAskEmptyOnly)
        {
            var emptyRooms = allRooms
                .Where(t => t.TrangThai == TrangThaiPhong.DangTrong)
                .OrderBy(t => t.MaPhong)
                .ToList();

            var occupiedRooms = allRooms
                .Where(t => t.TrangThai == TrangThaiPhong.DaChoThue)
                .OrderBy(t => t.MaPhong)
                .ToList();

            var processingRooms = allRooms
                .Where(t => t.TrangThai == TrangThaiPhong.DangXuLy)
                .OrderBy(t => t.MaPhong)
                .ToList();

            var sb = new StringBuilder();

            if (isAskEmptyOnly)
            {
                if (emptyRooms.Any())
                {
                    decimal potentialLoss = emptyRooms.Sum(r => r.Gia);
                    sb.AppendLine($"🏠 **DANH SÁCH PHÒNG ĐANG TRỐNG ({emptyRooms.Count} phòng):**\n");
                    foreach (var r in emptyRooms)
                    {
                        string catName = r.Category != null ? r.Category.TenDanhMuc : "Tiêu chuẩn";
                        sb.AppendLine($"• **Phòng {r.MaPhong}** - {r.TieuDe} ({catName})");
                        sb.AppendLine($"  - Giá thuê: **{r.Gia:N0}đ/tháng** | Tiền cọc: {r.TienCoc:N0}đ | Diện tích: {r.DienTich}m²");
                    }
                    sb.AppendLine($"\n💡 *Doanh thu tiềm năng chưa khai thác từ {emptyRooms.Count} phòng trống này là **{potentialLoss:N0}đ/tháng**.*");
                }
                else
                {
                    sb.AppendLine($"🏠 **THÔNG BÁO TÌNH TRẠNG PHÒNG (POSTGRESQL):**\n" +
                                   $"Hiện tại hệ thống **không còn phòng trống**.\n" +
                                   $"• Đang cho thuê: {occupiedRooms.Count} phòng\n" +
                                   $"• Đang trong tình trạng xử lý / bảo trì: {processingRooms.Count} phòng.");
                    if (occupiedRooms.Any())
                    {
                        sb.AppendLine("\nDanh sách phòng đang cho thuê: " + string.Join(", ", occupiedRooms.Select(r => "Phòng " + r.MaPhong)));
                    }
                }
                return sb.ToString();
            }

            sb.AppendLine($"🏠 **DANH SÁCH TẤT CẢ CÁC PHÒNG TRONG HỆ THỐNG ({allRooms.Count} phòng):**\n");
            foreach (var r in allRooms)
            {
                string statusStr = r.TrangThai switch
                {
                    TrangThaiPhong.DangTrong => "🟢 Đang trống",
                    TrangThaiPhong.DaChoThue => "🔴 Đã cho thuê",
                    TrangThaiPhong.DangXuLy => "🟡 Đang xử lý/bảo trì",
                    _ => "⚪ Khác"
                };
                sb.AppendLine($"• **Phòng {r.MaPhong}** ({r.TieuDe}) - {statusStr} | Giá: **{r.Gia:N0}đ/tháng** | {r.DienTich}m²");
            }
            return sb.ToString();
        }

        private async Task<string> AnalyzeTenantsAsync()
        {
            var tenants = await _context.KhachThues
                .Include(k => k.Tro)
                .Where(k => k.TrangThai == "DangThue")
                .OrderBy(k => k.Tro != null ? k.Tro.MaPhong : "")
                .ToListAsync();

            if (!tenants.Any())
            {
                return "👥 **DỮ LIỆU KHÁCH THUÊ (POSTGRESQL):**\nHiện tại chưa ghi nhận khách thuê nào ở trạng thái 'Đang thuê'.";
            }

            var sb = new StringBuilder();
            sb.AppendLine($"👥 **DANH SÁCH KHÁCH THUÊ ĐANG Ở ({tenants.Count} người):**\n");
            foreach (var t in tenants)
            {
                string roomStr = t.Tro != null ? $"Phòng **{t.Tro.MaPhong}**" : "Chưa gán phòng";
                sb.AppendLine($"• **{t.HoTen}** ({roomStr})");
                sb.AppendLine($"  - SĐT: `{t.SoDienThoai}` | CCCD: {t.SoCCCD}");
                sb.AppendLine($"  - Ngày vào ở: {t.NgayVaoO:dd/MM/yyyy} | Tiền cọc đã thu: {t.TienCocDaThu:N0}đ");
            }
            return sb.ToString();
        }

        private async Task<string> AnalyzeContractsAsync()
        {
            var next30Days = DateTime.Now.AddDays(30);
            var expiring = await _context.HopDongs
                .Include(h => h.Tro)
                .Include(h => h.KhachThue)
                .Where(h => h.TrangThai == "DangHieuLuc" && h.NgayKetThuc != null && h.NgayKetThuc <= next30Days)
                .OrderBy(h => h.NgayKetThuc)
                .ToListAsync();

            var activeCount = await _context.HopDongs.CountAsync(h => h.TrangThai == "DangHieuLuc");

            var sb = new StringBuilder();
            sb.AppendLine("📄 **BÁO CÁO HỢP ĐỒNG THUÊ (POSTGRESQL):**");
            sb.AppendLine($"• Tổng số hợp đồng đang có hiệu lực: **{activeCount}**");

            if (expiring.Any())
            {
                sb.AppendLine($"\n⚠️ **Có {expiring.Count} hợp đồng sắp hết hạn trong 30 ngày tới:**");
                foreach (var h in expiring)
                {
                    sb.AppendLine($"• Số HĐ: **{h.SoHopDong}** - Phòng: **{((h.Tro != null) ? h.Tro.MaPhong : "N/A")}**");
                    sb.AppendLine($"  - Khách: {((h.KhachThue != null) ? h.KhachThue.HoTen : "N/A")} | Hết hạn: **{h.NgayKetThuc:dd/MM/yyyy}** (Giá: {h.GiaThueHangThang:N0}đ)");
                }
            }
            else
            {
                sb.AppendLine("✅ Trong 30 ngày tới không có hợp đồng nào hết hạn.");
            }
            return sb.ToString();
        }

        private async Task<string> AnalyzeRepairsAsync()
        {
            var repairs = await _context.YeuCauSuaChuas
                .Include(y => y.Tro)
                .Where(y => y.TrangThai == "Moi" || y.TrangThai == "DaTiepNhan" || y.TrangThai == "ChoKhachThanhToan")
                .OrderByDescending(y => y.NgayGui)
                .ToListAsync();

            if (!repairs.Any())
            {
                return "🛠️ **DỮ LIỆU SỬA CHỮA (POSTGRESQL):**\nHiện không có sự cố hoặc yêu cầu sửa chữa nào đang tồn đọng.";
            }

            var sb = new StringBuilder();
            sb.AppendLine($"🛠️ **DANH SÁCH SỰ CỐ PHÒNG ỐC CẦN XỬ LÝ ({repairs.Count} yêu cầu):**");
            foreach (var r in repairs)
            {
                sb.AppendLine($"• **Phòng {((r.Tro != null) ? r.Tro.MaPhong : "N/A")}**: {r.TieuDe}");
                sb.AppendLine($"  - Nội dung: {r.NoiDung} | Trạng thái: **{r.TrangThai}** | Dự toán: {r.ChiPhiSuaChua:N0}đ");
            }
            return sb.ToString();
        }

        private async Task<string> AnalyzeServicesAsync()
        {
            var services = await _context.DichVus.Where(d => d.TrangThai).ToListAsync();
            if (!services.Any())
            {
                return "⚡ Chưa có biểu phí dịch vụ nào được thiết lập trong database.";
            }

            var sb = new StringBuilder();
            sb.AppendLine("⚡ **BẢNG GIÁ DỊCH VỤ HIỆN HÀNH (POSTGRESQL):**");
            foreach (var s in services)
            {
                sb.AppendLine($"• **{s.TenDichVu}**: **{s.DonGia:N0}đ** / {s.DonViTinh}");
            }
            return sb.ToString();
        }

        private async Task<string> AnswerSpecificRoomAsync(Tro room)
        {
            var tenant = await _context.KhachThues
                .FirstOrDefaultAsync(k => k.TroId == room.Id && k.TrangThai == "DangThue");

            var contract = await _context.HopDongs
                .Include(h => h.KhachThue)
                .FirstOrDefaultAsync(h => h.TroId == room.Id && h.TrangThai == "DangHieuLuc");

            var unpaidInvs = await _context.HoaDons
                .Where(h => h.TroId == room.Id && (h.TrangThai == "ChuaThanhToan" || h.TrangThai == "QuaHan"))
                .ToListAsync();

            var repairs = await _context.YeuCauSuaChuas
                .Where(y => y.TroId == room.Id && (y.TrangThai == "Moi" || y.TrangThai == "DaTiepNhan"))
                .ToListAsync();

            string statusStr = room.TrangThai switch
            {
                TrangThaiPhong.DangTrong => "🟢 Đang trống (Sẵn sàng cho thuê)",
                TrangThaiPhong.DaChoThue => "🔴 Đã cho thuê",
                TrangThaiPhong.DangXuLy => "🟡 Đang xử lý / sửa chữa",
                _ => "Khác"
            };

            var sb = new StringBuilder();
            sb.AppendLine($"🏠 **DỮ LIỆU CHI TIẾT PHÒNG {room.MaPhong}** ({room.TieuDe}):");
            sb.AppendLine($"• **Trạng thái**: {statusStr}");
            sb.AppendLine($"• **Giá thuê**: **{room.Gia:N0}đ/tháng** | Tiền cọc: {room.TienCoc:N0}đ | Diện tích: {room.DienTich}m²");

            if (tenant != null)
            {
                sb.AppendLine($"\n👥 **Khách đang thuê**: **{tenant.HoTen}**");
                sb.AppendLine($"• SĐT: `{tenant.SoDienThoai}` | CCCD: {tenant.SoCCCD}");
                sb.AppendLine($"• Ngày vào ở: {tenant.NgayVaoO:dd/MM/yyyy} | Cọc đã nộp: {tenant.TienCocDaThu:N0}đ");
            }
            else
            {
                sb.AppendLine("\n👥 **Khách thuê**: Hiện tại phòng này chưa có khách thuê (Đang trống).");
            }

            if (contract != null)
            {
                sb.AppendLine($"\n📄 **Hợp đồng**: Số {contract.SoHopDong}");
                sb.AppendLine($"• Hiệu lực từ: {contract.NgayBatDau:dd/MM/yyyy} đến **{contract.NgayKetThuc:dd/MM/yyyy}** (Tiền thuê: {contract.GiaThueHangThang:N0}đ/tháng)");
            }

            if (unpaidInvs.Any())
            {
                var totalDebt = unpaidInvs.Sum(i => i.TongTien);
                sb.AppendLine($"\n💰 **Công nợ tiền phòng**: Đang nợ **{totalDebt:N0}đ** ({unpaidInvs.Count} hóa đơn chưa thanh toán)");
            }

            if (repairs.Any())
            {
                sb.AppendLine($"\n🛠️ **Sự cố đang xử lý**: {repairs.Count} yêu cầu ({string.Join(", ", repairs.Select(r => r.TieuDe))})");
            }

            return sb.ToString();
        }

        private async Task SaveAssistantMessageAsync(int conversationId, string reply)
        {
            var botMsg = new Message
            {
                ConversationId = conversationId,
                Sender = "assistant",
                Content = reply,
                CreatedAt = DateTime.UtcNow
            };

            _context.Messages.Add(botMsg);
            await _context.SaveChangesAsync();
        }

        private static string NormalizeText(string input)
        {
            if (string.IsNullOrWhiteSpace(input)) return string.Empty;

            string text = input.Trim().ToLowerInvariant().Replace('đ', 'd');
            string decomposed = text.Normalize(NormalizationForm.FormD);
            var result = new StringBuilder();

            foreach (char c in decomposed)
            {
                if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
                {
                    result.Append(c);
                }
            }

            return result.ToString().Normalize(NormalizationForm.FormC);
        }

        [HttpGet("history/{conversationId}")]
        public async Task<IActionResult> GetHistory(int conversationId)
        {
            var exists = await _context.Conversations.AnyAsync(c => c.Id == conversationId);

            if (!exists)
            {
                return NotFound(new
                {
                    message = "Không tìm thấy cuộc hội thoại."
                });
            }

            var messages = await _context.Messages
                .Where(m => m.ConversationId == conversationId)
                .OrderBy(m => m.Id)
                .ToListAsync();

            return Ok(messages);
        }
    }
}