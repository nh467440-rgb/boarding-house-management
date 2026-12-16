using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace BaiCuoiKy.Models
{
    public class HoaDon
    {
        [Key]
        public int Id { get; set; }

        [Required]
        public int TroId { get; set; }

        [ForeignKey(nameof(TroId))]
        public Tro Tro { get; set; }

        [Required]
        [StringLength(450)]
        public string UserId { get; set; }

        [ForeignKey(nameof(UserId))]
        public ApplicationUser User { get; set; }

        public int? HopDongId { get; set; }

        [ForeignKey(nameof(HopDongId))]
        public HopDong HopDong { get; set; }

        public int? ChiSoDienNuocId { get; set; }

        [ForeignKey(nameof(ChiSoDienNuocId))]
        public ChiSoDienNuoc ChiSoDienNuoc { get; set; }

        [Required(ErrorMessage = "Tháng không được để trống")]
        [Range(1, 12, ErrorMessage = "Tháng phải từ 1 đến 12")]
        public int Thang { get; set; }

        [Required(ErrorMessage = "Năm không được để trống")]
        [Range(2000, 2100, ErrorMessage = "Năm không hợp lệ")]
        public int Nam { get; set; }

        [Required]
        [Column(TypeName = "decimal(18,2)")]
        [Range(0, double.MaxValue)]
        public decimal TienPhong { get; set; }

        [Required]
        [Column(TypeName = "decimal(18,2)")]
        [Range(0, double.MaxValue)]
        public decimal TienDien { get; set; }

        [Required]
        [Column(TypeName = "decimal(18,2)")]
        [Range(0, double.MaxValue)]
        public decimal TienNuoc { get; set; }

        [Required]
        [Column(TypeName = "decimal(18,2)")]
        [Range(0, double.MaxValue)]
        public decimal TienDichVuKhac { get; set; }

        [Required]
        [Column(TypeName = "decimal(18,2)")]
        [Range(0, double.MaxValue)]
        public decimal TongTien { get; set; }

        [Required]
        [StringLength(50)]
        public string TrangThai { get; set; } = "ChuaThanhToan";
        // ChuaThanhToan, ChoXacNhan, DaThanhToan, QuaHan

        [Required]
        public DateTime NgayLap { get; set; } = DateTime.Now;

        public DateTime? NgayThanhToan { get; set; }

        public string? GhiChu { get; set; }

        public DateTime? NgayKhachGuiXacNhan { get; set; }

        public ICollection<LichSuThanhToan> LichSuThanhToans { get; set; } = new List<LichSuThanhToan>();

        public DateTime TuNgay { get; set; }
        public DateTime DenNgay { get; set; }
    }
}