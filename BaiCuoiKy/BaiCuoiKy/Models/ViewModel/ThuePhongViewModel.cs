using System;
using System.ComponentModel.DataAnnotations;

namespace BaiCuoiKy.Models.ViewModel
{
    public class ThuePhongViewModel
    {
        public int TroId { get; set; }
        public string? MaPhong { get; set; }
        public string? TieuDe { get; set; }
        public decimal Gia { get; set; }
        public decimal TienCoc { get; set; }

        [Required(ErrorMessage = "Vui lòng nhập họ tên")]
        public string HoTen { get; set; } = string.Empty;

        [Required(ErrorMessage = "Vui lòng nhập email")]
        [EmailAddress(ErrorMessage = "Email không đúng định dạng")]
        public string Email { get; set; } = string.Empty;

        [Required(ErrorMessage = "Vui lòng nhập số điện thoại")]
        public string SoDienThoai { get; set; } = string.Empty;

        [Required(ErrorMessage = "Vui lòng nhập số CCCD")]
        public string SoCCCD { get; set; } = string.Empty;

        [Required(ErrorMessage = "Vui lòng nhập địa chỉ")]
        public string DiaChi { get; set; } = string.Empty;

        [Required(ErrorMessage = "Vui lòng chọn ngày dự kiến vào ở")]
        [DataType(DataType.Date)]
        public DateTime NgayNhan { get; set; } = DateTime.Today.AddDays(1);

        public string? GhiChu { get; set; }

        public bool DaChuyenKhoanTienCoc { get; set; }
    }
}
