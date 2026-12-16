using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace BaiCuoiKy.Models
{
    public enum TrangThaiDichVu
    {
        Nhap = 0,
        HoatDong = 1,
        Ngung = 2
    }

    public class DichVu
    {
        [Key]
        public int Id { get; set; }

        [Required(ErrorMessage = "Tên dịch vụ không được để trống")]
        [StringLength(100)]
        [Display(Name = "Tên dịch vụ")]
        public string TenDichVu { get; set; } = string.Empty;

        [Required(ErrorMessage = "Đơn vị tính không được để trống")]
        [StringLength(50)]
        [Display(Name = "Đơn vị tính")]
        public string DonViTinh { get; set; } = string.Empty;

        [Required(ErrorMessage = "Đơn giá không được để trống")]
        [Column(TypeName = "decimal(18,2)")]
        [Range(0, double.MaxValue, ErrorMessage = "Đơn giá không được âm")]
        [Display(Name = "Đơn giá")]
        public decimal DonGia { get; set; }

        // Cột cũ đang có trong database. Vẫn giữ để không làm hỏng dữ liệu cũ.
        // Khi đổi trạng thái nhanh, controller sẽ tự đồng bộ:
        // Hoạt động => true, Nháp/Ngưng => false.
        [Required]
        [Display(Name = "Hoạt động")]
        public bool TrangThai { get; set; } = true;

        [Required]
        [Display(Name = "Trạng thái")]
        public TrangThaiDichVu TrangThaiDichVu { get; set; } = TrangThaiDichVu.HoatDong;
    }
}
