using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace BaiCuoiKy.Models
{
    public class KhachThue
    {
        [Key]
        public int Id { get; set; }

        [Required]
        [StringLength(20)]
        public string MaKhachThue { get; set; } = string.Empty;

        [Required]
        [StringLength(100)]
        public string HoTen { get; set; } = string.Empty;

        [Required]
        [StringLength(12)]
        public string SoCCCD { get; set; } = string.Empty;

        [Required]
        [StringLength(10)]
        public string SoDienThoai { get; set; } = string.Empty;

        [Required]
        [StringLength(100)]
        public string Email { get; set; } = string.Empty;

        public int? TroId { get; set; }

        public DateTime NgayVaoO { get; set; }

        [StringLength(30)]
        public string TrangThai { get; set; } = "DangThue";

        [Required]
        public string UserId { get; set; } = string.Empty;

        [ForeignKey("UserId")]
        public ApplicationUser? User { get; set; }

        [ForeignKey("TroId")]
        public Tro? Tro { get; set; }

        public decimal TienCocYeuCau { get; set; }

        public decimal TienCocDaThu { get; set; }

        public DateTime? NgayThuCoc { get; set; }

        public string TrangThaiCoc { get; set; } = "ChuaThu";

        public decimal TienKhauTruCoc { get; set; }

        public decimal TienHoanCoc { get; set; }

        public DateTime? NgayRoiDi { get; set; }

        public string? GhiChuCoc { get; set; }
    }
}
