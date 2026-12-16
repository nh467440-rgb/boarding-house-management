using BaiCuoiKy.Models;
using Microsoft.AspNetCore.Http;
using System.ComponentModel.DataAnnotations;

namespace BaiCuoiKy.Models.ViewModel
{
    public class CreateTroViewModel
    {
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

        public List<IFormFile> Images { get; set; } = new List<IFormFile>();

        public int MainImageIndex { get; set; } = 0;
    }
}