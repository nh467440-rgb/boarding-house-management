using System.ComponentModel.DataAnnotations;

namespace BaiCuoiKy.Models.ViewModel
{
    public class BaoGiaSuaChuaViewModel
    {
        public int Id { get; set; }

        [Range(0, double.MaxValue, ErrorMessage = "Chi phí sửa chữa không hợp lệ")]
        public decimal ChiPhiSuaChua { get; set; }

        public bool CanKhachThanhToan { get; set; }

        [StringLength(500)]
        public string? GhiChuAdmin { get; set; }
    }
}
