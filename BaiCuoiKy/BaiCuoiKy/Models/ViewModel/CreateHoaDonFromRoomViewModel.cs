using System.ComponentModel.DataAnnotations;

namespace BaiCuoiKy.Models.ViewModel
{
    public class CreateHoaDonFromRoomViewModel
    {
        public int TroId { get; set; }

        public int? KhachThueId { get; set; }

        public string? UserId { get; set; }

        public int? HopDongId { get; set; }

        public string MaPhong { get; set; } = string.Empty;

        public string TenPhong { get; set; } = string.Empty;

        public string TenKhachThue { get; set; } = string.Empty;

        public string SoDienThoai { get; set; } = string.Empty;

        public string Email { get; set; } = string.Empty;

        public DateTime? NgayVaoO { get; set; }

        [Range(1, 12, ErrorMessage = "Tháng phải từ 1 đến 12")]
        public int Thang { get; set; } = DateTime.Now.Month;

        [Range(2000, 2100, ErrorMessage = "Năm không hợp lệ")]
        public int Nam { get; set; } = DateTime.Now.Year;

        public decimal TienPhong { get; set; }

        public decimal DonGiaDien { get; set; }

        public decimal DonGiaNuoc { get; set; }

        public decimal TienDichVuKhac { get; set; }

        public int ChiSoDienCu { get; set; }

        public int ChiSoDienMoi { get; set; }

        public int DienTieuThu { get; set; }

        public int ChiSoNuocCu { get; set; }

        public int ChiSoNuocMoi { get; set; }

        public int NuocTieuThu { get; set; }

        public decimal TienDien { get; set; }

        public decimal TienNuoc { get; set; }

        public decimal TongTien { get; set; }

        public string? GhiChu { get; set; }
        public DateTime TuNgay { get; set; }

        public DateTime DenNgay { get; set; }

        public int SoNgayTrongThang { get; set; }

        public int SoNgayTinhTien { get; set; }

        public decimal GiaPhongTheoThang { get; set; }

        public List<HoaDonServiceItemViewModel> DichVus { get; set; } = new();
    }

    public class HoaDonServiceItemViewModel
    {
        public int DichVuId { get; set; }

        public string TenDichVu { get; set; } = string.Empty;

        public string DonViTinh { get; set; } = string.Empty;

        public decimal DonGia { get; set; }

        public string LoaiTinh { get; set; } = "CoDinh";
    }
}