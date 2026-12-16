using System.ComponentModel.DataAnnotations;

namespace BaiCuoiKy.Models
{
    public class ThongTinNhaTro
    {
        public int Id { get; set; }

        [Required(ErrorMessage = "Vui lòng nhập tên nhà trọ.")]
        [StringLength(150)]
        public string TenNhaTro { get; set; } = string.Empty;

        [Required(ErrorMessage = "Vui lòng nhập tên chủ trọ.")]
        [StringLength(150)]
        public string TenChuTro { get; set; } = string.Empty;

        [Required(ErrorMessage = "Vui lòng nhập số điện thoại.")]
        [StringLength(20)]
        public string SoDienThoai { get; set; } = string.Empty;

        [StringLength(150)]
        public string? Email { get; set; }

        [Required(ErrorMessage = "Vui lòng nhập địa chỉ nhà trọ.")]
        [StringLength(300)]
        public string DiaChi { get; set; } = string.Empty;

        [StringLength(500)]
        public string? GhiChuHoaDon { get; set; }

        public bool DangSuDung { get; set; } = true;

        public DateTime NgayCapNhat { get; set; } = DateTime.Now;
    }
}
