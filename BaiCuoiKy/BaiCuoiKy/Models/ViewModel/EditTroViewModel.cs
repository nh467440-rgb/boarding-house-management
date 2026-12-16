using BaiCuoiKy.Models;
using System.ComponentModel.DataAnnotations;

namespace BaiCuoiKy.Models.ViewModel
{
    public class EditTroViewModel
    {
        public int Id { get; set; }

        [Required(ErrorMessage = "Tên phòng không được để trống")]
        public string TieuDe { get; set; } = string.Empty;

        [Required(ErrorMessage = "Mã phòng không được để trống")]
        public string MaPhong { get; set; } = string.Empty;

        public decimal Gia { get; set; }

        public decimal TienCoc { get; set; }

        public double DienTich { get; set; }

        public string MoTa { get; set; } = string.Empty;

        public TrangThaiPhong TrangThai { get; set; } = TrangThaiPhong.DangTrong;

        public int? CategoryId { get; set; }

        public List<Category> Categories { get; set; } = new List<Category>();

        public List<DichVu> DichVus { get; set; } = new List<DichVu>();

        public List<int> SelectedDichVuIds { get; set; } = new List<int>();
    }
}