using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace BaiCuoiKy.Models
{
    public class LichSuThanhToan
    {
        [Key]
        public int Id { get; set; }

        public int? HoaDonId { get; set; }

        [ForeignKey(nameof(HoaDonId))]
        public HoaDon? HoaDon { get; set; }

        public int? YeuCauSuaChuaId { get; set; }

        [ForeignKey(nameof(YeuCauSuaChuaId))]
        public YeuCauSuaChua? YeuCauSuaChua { get; set; }

        [Required]
        [StringLength(50)]
        public string LoaiGiaoDich { get; set; } = "HoaDon";
        // HoaDon, SuaChua

        [StringLength(100)]
        public string? MaGiaoDich { get; set; }

        [StringLength(300)]
        public string? NoiDungChuyenKhoan { get; set; }

        [Required]
        public DateTime NgayThanhToan { get; set; } = DateTime.Now;

        [Required]
        [Column(TypeName = "decimal(18,2)")]
        public decimal SoTien { get; set; }

        [Required]
        [StringLength(50)]
        public string PhuongThuc { get; set; } = "ChuyenKhoan";

        [StringLength(450)]
        public string? NguoiXacNhanId { get; set; }

        [ForeignKey(nameof(NguoiXacNhanId))]
        public ApplicationUser? NguoiXacNhan { get; set; }

        [StringLength(1000)]
        public string? GhiChu { get; set; }
    }
}
