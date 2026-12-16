namespace BaiCuoiKy.Models.ViewModel
{
    public class AdminDoanhThuViewModel
    {
        public int Nam { get; set; }
        public decimal TongDoanhThu { get; set; }
        public decimal DoanhThuThangNay { get; set; }
        public decimal TongConNo { get; set; }
        public decimal ChoXacNhan { get; set; }
        public int SoHoaDonDaThanhToan { get; set; }
        public int SoHoaDonChuaThanhToan { get; set; }
        public int SoHoaDonChoXacNhan { get; set; }
        public int TongSoPhong { get; set; }
        public int PhongDangThue { get; set; }
        public int PhongTrong { get; set; }
        public List<DoanhThuTheoThangItem> DoanhThuTheoThang { get; set; } = new();
        public List<DoanhThuTheoPhongItem> TopPhongDoanhThu { get; set; } = new();
        public List<ThanhToanGanDayItem> ThanhToanGanDay { get; set; } = new();
    }

    public class DoanhThuTheoThangItem
    {
        public int Thang { get; set; }
        public decimal DoanhThu { get; set; }
        public int SoHoaDon { get; set; }
    }

    public class DoanhThuTheoPhongItem
    {
        public int TroId { get; set; }
        public string MaPhong { get; set; } = string.Empty;
        public string TenPhong { get; set; } = string.Empty;
        public decimal DoanhThu { get; set; }
        public int SoHoaDon { get; set; }
    }

    public class ThanhToanGanDayItem
    {
        public int HoaDonId { get; set; }
        public string MaPhong { get; set; } = string.Empty;
        public string KhachThue { get; set; } = string.Empty;
        public decimal SoTien { get; set; }
        public DateTime NgayThanhToan { get; set; }
        public string PhuongThuc { get; set; } = string.Empty;
    }
}
