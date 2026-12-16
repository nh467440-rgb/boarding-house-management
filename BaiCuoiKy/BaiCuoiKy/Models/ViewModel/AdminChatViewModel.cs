using BaiCuoiKy.Models;

namespace BaiCuoiKy.Models.ViewModel
{
    public class AdminChatThreadViewModel
    {
        public string UserId { get; set; } = string.Empty;
        public string TenKhach { get; set; } = "Khách thuê";
        public string? Email { get; set; }
        public string? MaPhong { get; set; }
        public string TinNhanCuoi { get; set; } = string.Empty;
        public DateTime NgayGuiCuoi { get; set; }
        public int SoTinChuaDoc { get; set; }
    }

    public class AdminChatDetailViewModel
    {
        public string UserId { get; set; } = string.Empty;
        public string TenKhach { get; set; } = "Khách thuê";
        public string? Email { get; set; }
        public string? MaPhong { get; set; }
        public List<ChatMessage> TinNhans { get; set; } = new();
    }
}
