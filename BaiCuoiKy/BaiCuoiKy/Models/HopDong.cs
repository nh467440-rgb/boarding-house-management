using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace BaiCuoiKy.Models
{
    public class HopDong
    {
        public int Id { get; set; }

        [Required]
        public string SoHopDong { get; set; } = string.Empty;

        public int TroId { get; set; }
        public Tro? Tro { get; set; }

        public int? KhachThueId { get; set; }
        public KhachThue? KhachThue { get; set; }

        public string UserId { get; set; } = string.Empty;
        public ApplicationUser? User { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal GiaThueHangThang { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal TienCoc { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal TienCocDaThu { get; set; }

        public DateTime? NgayThuCoc { get; set; }

        public string TrangThaiCoc { get; set; } = "ChuaThu";

        public DateTime NgayBatDau { get; set; }

        public DateTime? NgayKetThuc { get; set; }

        public DateTime NgayTao { get; set; } = DateTime.Now;

        public string TrangThai { get; set; } = "DangHieuLuc";

        public string? DieuKhoan { get; set; }

        public string? GhiChu { get; set; }
        public int? BookingId { get; set; }

        public Booking? Booking { get; set; }
    }
}