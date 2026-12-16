using System.ComponentModel.DataAnnotations;

namespace BaiCuoiKy.Models
{
    public class LichSuHoatDong
    {
        [Key]
        public int Id { get; set; }

        [Required]
        [StringLength(80)]
        public string LoaiHoatDong { get; set; } = string.Empty;

        [Required]
        [StringLength(500)]
        public string NoiDung { get; set; } = string.Empty;

        [StringLength(250)]
        public string? Link { get; set; }

        [StringLength(450)]
        public string? NguoiThucHienId { get; set; }

        [StringLength(150)]
        public string? TenNguoiThucHien { get; set; }

        public DateTime ThoiGian { get; set; } = DateTime.Now;
    }
}
