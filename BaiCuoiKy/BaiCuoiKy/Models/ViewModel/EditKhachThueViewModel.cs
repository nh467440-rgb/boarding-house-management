using Microsoft.AspNetCore.Mvc.Rendering;
using System.ComponentModel.DataAnnotations;

namespace BaiCuoiKy.Models.ViewModel
{
    public class EditKhachThueViewModel
    {
        public int Id { get; set; }

        public string MaKhachThue { get; set; } = string.Empty;

        [Required(ErrorMessage = "Vui lòng nhập họ tên")]
        public string HoTen { get; set; } = string.Empty;

        [Required(ErrorMessage = "Vui lòng nhập số CCCD")]
        [StringLength(12, MinimumLength = 12, ErrorMessage = "CCCD phải gồm 12 số")]
        public string SoCCCD { get; set; } = string.Empty;

        [Required(ErrorMessage = "Vui lòng nhập số điện thoại")]
        [StringLength(10, MinimumLength = 10, ErrorMessage = "Số điện thoại phải gồm 10 số")]
        public string SoDienThoai { get; set; } = string.Empty;

        [Required(ErrorMessage = "Vui lòng nhập email")]
        [EmailAddress(ErrorMessage = "Email không hợp lệ")]
        public string Email { get; set; } = string.Empty;

        public int? TroId { get; set; }

        [Required(ErrorMessage = "Vui lòng chọn ngày vào ở")]
        public DateTime NgayVaoO { get; set; }

        public string TrangThai { get; set; } = "DangThue";

        public string UserId { get; set; } = string.Empty;

        public List<SelectListItem> DanhSachPhong { get; set; } = new();

        public decimal TienCocYeuCau { get; set; }
        public decimal TienCocDaThu { get; set; }
        public DateTime? NgayThuCoc { get; set; }
        public string TrangThaiCoc { get; set; } = "ChuaThu";
        public decimal TienKhauTruCoc { get; set; }
        public decimal TienHoanCoc { get; set; }
        public string? GhiChuCoc { get; set; }

        public DateTime NgayBatDauHopDong { get; set; } = DateTime.Today;
        public DateTime? NgayKetThucHopDong { get; set; }
        public string? DieuKhoanHopDong { get; set; }

    }
}