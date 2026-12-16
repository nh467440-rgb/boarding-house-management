using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace BaiCuoiKy.Models
{
    public class ChiSoDienNuoc
    {
        [Key]
        public int Id { get; set; }

        [Required]
        public int TroId { get; set; }

        [ForeignKey(nameof(TroId))]
        public Tro Tro { get; set; }

        [Required(ErrorMessage = "Tháng không được để trống")]
        [Range(1, 12, ErrorMessage = "Tháng phải từ 1 đến 12")]
        public int Thang { get; set; }

        [Required(ErrorMessage = "Năm không được để trống")]
        [Range(2000, 2100, ErrorMessage = "Năm không hợp lệ")]
        public int Nam { get; set; }

        [Required(ErrorMessage = "Chỉ số điện cũ không được để trống")]
        [Range(0, int.MaxValue, ErrorMessage = "Chỉ số điện cũ không được âm")]
        public int ChiSoDienCu { get; set; }

        [Required(ErrorMessage = "Chỉ số điện mới không được để trống")]
        [Range(0, int.MaxValue, ErrorMessage = "Chỉ số điện mới không được âm")]
        public int ChiSoDienMoi { get; set; }

        [Required]
        [Range(0, int.MaxValue)]
        public int DienTieuThu { get; set; }

        [Required(ErrorMessage = "Chỉ số nước cũ không được để trống")]
        [Range(0, int.MaxValue, ErrorMessage = "Chỉ số nước cũ không được âm")]
        public int ChiSoNuocCu { get; set; }

        [Required(ErrorMessage = "Chỉ số nước mới không được để trống")]
        [Range(0, int.MaxValue, ErrorMessage = "Chỉ số nước mới không được âm")]
        public int ChiSoNuocMoi { get; set; }

        [Required]
        [Range(0, int.MaxValue)]
        public int NuocTieuThu { get; set; }

        [Required]
        public DateTime NgayNhap { get; set; } = DateTime.Now;
    }
}