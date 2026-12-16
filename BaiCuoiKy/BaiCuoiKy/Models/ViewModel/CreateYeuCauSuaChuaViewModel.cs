using System.ComponentModel.DataAnnotations;

namespace BaiCuoiKy.Models.ViewModel
{
    public class CreateYeuCauSuaChuaViewModel
    {
        [Required(ErrorMessage = "Vui lòng chọn phòng")]
        public int TroId { get; set; }

        [Required(ErrorMessage = "Vui lòng nhập tiêu đề yêu cầu")]
        [StringLength(150)]
        public string TieuDe { get; set; } = string.Empty;

        [Required(ErrorMessage = "Vui lòng nhập nội dung cần sửa chữa")]
        public string NoiDung { get; set; } = string.Empty;

        public string? GhiChuAdmin { get; set; }
    }
}
