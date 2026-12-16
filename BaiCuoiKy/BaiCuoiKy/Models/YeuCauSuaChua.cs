using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace BaiCuoiKy.Models
{
    public class YeuCauSuaChua
    {
        [Key]
        public int Id { get; set; }

        [Required]
        public int TroId { get; set; }

        [ForeignKey(nameof(TroId))]
        public Tro? Tro { get; set; }

        public int? KhachThueId { get; set; }

        [ForeignKey(nameof(KhachThueId))]
        public KhachThue? KhachThue { get; set; }

        [Required]
        [StringLength(450)]
        public string UserId { get; set; } = string.Empty;

        [ForeignKey(nameof(UserId))]
        public ApplicationUser? User { get; set; }

        [Required(ErrorMessage = "Vui lòng nhập tiêu đề yêu cầu")]
        [StringLength(150)]
        public string TieuDe { get; set; } = string.Empty;

        [Required(ErrorMessage = "Vui lòng nhập nội dung cần sửa chữa")]
        public string NoiDung { get; set; } = string.Empty;

        [StringLength(500)]
        public string? GhiChuAdmin { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        [Range(0, double.MaxValue, ErrorMessage = "Chi phí sửa chữa không hợp lệ")]
        public decimal ChiPhiSuaChua { get; set; }

        public bool CanKhachThanhToan { get; set; } = false;

        [Required]
        [StringLength(50)]
        public string TrangThai { get; set; } = "Moi";
        // Moi, DaTiepNhan, ChoKhachThanhToan, ChoXacNhanThanhToan, DaThanhToan, HoanThanh, Huy

        public DateTime NgayGui { get; set; } = DateTime.Now;

        public DateTime? NgayTiepNhan { get; set; }

        public DateTime? NgayBaoGia { get; set; }

        public DateTime? NgayKhachGuiXacNhan { get; set; }

        public DateTime? NgayXacNhanThanhToan { get; set; }

        public DateTime? NgayHoanThanh { get; set; }
    }
}
