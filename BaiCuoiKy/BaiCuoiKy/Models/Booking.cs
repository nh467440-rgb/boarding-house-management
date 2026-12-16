using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace BaiCuoiKy.Models
{
    public class Booking
    {
        [Key]
        public int Id { get; set; }

        public DateTime NgayDat { get; set; } = DateTime.Now;
        public DateTime NgayNhan { get; set; }

        // ChoDuyet, HoanTat, DaTuChoi, DaHuy, DaTraPhong...
        public string TrangThai { get; set; } = "ChoDuyet";

        [Column(TypeName = "decimal(18,2)")]
        public decimal TienCoc { get; set; }

        [StringLength(100)]
        public string? HoTen { get; set; }

        [StringLength(100)]
        public string? Email { get; set; }

        [StringLength(20)]
        public string? SoDienThoai { get; set; }

        [StringLength(20)]
        public string? SoCCCD { get; set; }

        [StringLength(255)]
        public string? DiaChi { get; set; }

        public string? GhiChu { get; set; }

        public string? LyDoTuChoi { get; set; }

        public DateTime? NgayDuyet { get; set; }

        // FK
        public string UserId { get; set; } = string.Empty;
        [ForeignKey("UserId")]
        public virtual ApplicationUser? User { get; set; }

        public int TroId { get; set; }
        [ForeignKey("TroId")]
        public virtual Tro? Tro { get; set; }
    }
}
