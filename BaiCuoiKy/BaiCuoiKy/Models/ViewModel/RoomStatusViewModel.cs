using BaiCuoiKy.Models;

namespace BaiCuoiKy.Models.ViewModel
{
    public class RoomStatusViewModel
    {
        public int TroId { get; set; }

        public string MaPhong { get; set; } = string.Empty;

        public string TieuDe { get; set; } = string.Empty;

        public decimal Gia { get; set; }

        public decimal TienCoc { get; set; }

        public double DienTich { get; set; }

        public TrangThaiPhong TrangThai { get; set; }

        public string? TenDanhMuc { get; set; }

        public int? KhachThueId { get; set; }

        public string? TenKhachThue { get; set; }

        public string? SoDienThoai { get; set; }

        public DateTime? NgayVaoO { get; set; }

        public bool DangCoKhach => KhachThueId.HasValue;

        public string TenTrangThai
        {
            get
            {
                if (DangCoKhach || TrangThai == TrangThaiPhong.DaChoThue)
                    return "Đang có khách";

                if (TrangThai == TrangThaiPhong.DangXuLy)
                    return "Đang xử lý";

                return "Đang trống";
            }
        }

        public string CssClass
        {
            get
            {
                if (DangCoKhach || TrangThai == TrangThaiPhong.DaChoThue)
                    return "occupied";

                if (TrangThai == TrangThaiPhong.DangXuLy)
                    return "processing";

                return "available";
            }
        }
    }
}