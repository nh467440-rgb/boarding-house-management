namespace BaiCuoiKy.Models.ViewModel
{
    public class LichSuTongHopViewModel
    {
        public string Tab { get; set; } = "phong";
        public int? TroId { get; set; }
        public int? Thang { get; set; }
        public int? Nam { get; set; }
        public string? TuKhoa { get; set; }
        public List<LichSuPhongItem> LichSuPhong { get; set; } = new();
        public List<LichSuThanhToanItem> LichSuThanhToan { get; set; } = new();
    }

    public class LichSuPhongItem
    {
        public int HopDongId { get; set; }
        public int TroId { get; set; }
        public string SoHopDong { get; set; } = string.Empty;
        public string MaPhong { get; set; } = string.Empty;
        public string TenPhong { get; set; } = string.Empty;
        public string KhachThue { get; set; } = string.Empty;
        public string SoDienThoai { get; set; } = string.Empty;
        public DateTime NgayBatDau { get; set; }
        public DateTime? NgayKetThuc { get; set; }
        public string TrangThai { get; set; } = string.Empty;
        public decimal GiaThue { get; set; }
        public decimal TienCoc { get; set; }
        public string GhiChu { get; set; } = string.Empty;
        public string LoaiHienThi { get; set; } = "Thuê phòng";

        public string LoaiSuKien => NgayKetThuc.HasValue && TrangThai == "DaKetThuc" ? "Rời phòng" : "Vào phòng";
        public DateTime ThoiDiemSuKien => NgayKetThuc ?? NgayBatDau;
    }

    public class LichSuThanhToanItem
    {
        public int LichSuId { get; set; }
        public int? HoaDonId { get; set; }
        public int? YeuCauSuaChuaId { get; set; }
        public int TroId { get; set; }
        public string LoaiGiaoDich { get; set; } = "HoaDon";
        public string LoaiHienThi { get; set; } = "Hóa đơn";
        public string MaGiaoDich { get; set; } = string.Empty;
        public string MaPhong { get; set; } = string.Empty;
        public string KhachThue { get; set; } = string.Empty;
        public int Thang { get; set; }
        public int Nam { get; set; }
        public DateTime NgayLapHoaDon { get; set; }
        public DateTime NgayThanhToan { get; set; }
        public decimal SoTien { get; set; }
        public string PhuongThuc { get; set; } = string.Empty;
        public string NguoiXacNhan { get; set; } = string.Empty;
        public string? GhiChu { get; set; }
        public string NoiDungChuyenKhoan { get; set; } = string.Empty;
        public string? QrThanhToanUrl { get; set; }
    }
}
