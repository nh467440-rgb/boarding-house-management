using System.ComponentModel.DataAnnotations;

namespace BaiCuoiKy.Models.ViewModel
{
    public class TraPhongViewModel
    {
        public int KhachThueId { get; set; }

        public int? TroId { get; set; }

        public int? HopDongId { get; set; }

        public string HoTen { get; set; } = string.Empty;

        public string SoDienThoai { get; set; } = string.Empty;

        public string Email { get; set; } = string.Empty;

        public string MaPhong { get; set; } = string.Empty;

        public string TenPhong { get; set; } = string.Empty;

        public DateTime NgayVaoO { get; set; }

        public DateTime NgayTraPhong { get; set; } = DateTime.Today;

        public decimal TienCocDaThu { get; set; }

        public decimal TongHoaDonChuaThanhToan { get; set; }

        [Range(0, double.MaxValue, ErrorMessage = "Tiền khấu trừ không hợp lệ")]
        public decimal TienKhauTruCoc { get; set; }

        public decimal TienHoanCoc { get; set; }

        public decimal KhachConPhaiTra { get; set; }

        public string? GhiChuTraPhong { get; set; }
    }
}