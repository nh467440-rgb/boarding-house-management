using System.ComponentModel.DataAnnotations;

namespace BaiCuoiKy.Models
{
    public class CaiDatThanhToan
    {
        [Key]
        public int Id { get; set; }

        [Required(ErrorMessage = "Tên ngân hàng không được để trống")]
        [StringLength(100)]
        public string TenNganHang { get; set; } = string.Empty;

        [Required(ErrorMessage = "Mã ngân hàng VietQR không được để trống")]
        [StringLength(50)]
        public string MaNganHang { get; set; } = string.Empty;

        [Required(ErrorMessage = "Số tài khoản không được để trống")]
        [StringLength(50)]
        public string SoTaiKhoan { get; set; } = string.Empty;

        [Required(ErrorMessage = "Tên chủ tài khoản không được để trống")]
        [StringLength(150)]
        public string TenChuTaiKhoan { get; set; } = string.Empty;

        [StringLength(255)]
        public string? GhiChu { get; set; }

        public bool DangSuDung { get; set; } = true;

        public DateTime NgayCapNhat { get; set; } = DateTime.Now;
    }
}
