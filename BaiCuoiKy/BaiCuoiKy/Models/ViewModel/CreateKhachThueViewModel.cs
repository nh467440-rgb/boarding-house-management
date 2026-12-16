using Microsoft.AspNetCore.Mvc.Rendering;
using System.ComponentModel.DataAnnotations;

namespace BaiCuoiKy.Models.ViewModel
{
    public class CreateKhachThueViewModel
    {
        [Required(ErrorMessage = "Vui lòng nhập họ tên khách thuê")]
        [StringLength(100)]
        public string HoTen { get; set; } = string.Empty;

        [Required(ErrorMessage = "Vui lòng nhập số CCCD")]
        [StringLength(12, MinimumLength = 12, ErrorMessage = "CCCD phải gồm 12 số")]
        public string SoCCCD { get; set; } = string.Empty;

        [Required(ErrorMessage = "Vui lòng nhập số điện thoại")]
        [StringLength(10, MinimumLength = 10, ErrorMessage = "Số điện thoại phải gồm 10 số")]
        public string SoDienThoai { get; set; } = string.Empty;

        [Required(ErrorMessage = "Vui lòng nhập email đăng nhập")]
        [EmailAddress(ErrorMessage = "Email không hợp lệ")]
        public string Email { get; set; } = string.Empty;

        [Required(ErrorMessage = "Vui lòng nhập mật khẩu mặc định")]
        [MinLength(6, ErrorMessage = "Mật khẩu phải có ít nhất 6 ký tự")]
        public string Password { get; set; } = string.Empty;

        [Required(ErrorMessage = "Vui lòng chọn phòng")]
        public int TroId { get; set; }

        [Required(ErrorMessage = "Vui lòng chọn ngày vào ở")]
        public DateTime NgayVaoO { get; set; } = DateTime.Today;

        public string TrangThai { get; set; } = "DangThue";

        public List<SelectListItem> DanhSachPhong { get; set; } = new();
        public decimal TienCocDaThu { get; set; }

        public DateTime? NgayThuCoc { get; set; }

        public DateTime NgayBatDauHopDong { get; set; } = DateTime.Today;

        public DateTime? NgayKetThucHopDong { get; set; }

        public string? DieuKhoanHopDong { get; set; }

        public string? GhiChuCoc { get; set; }
    }
}