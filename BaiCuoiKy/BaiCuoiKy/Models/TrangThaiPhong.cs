using System.ComponentModel.DataAnnotations;

namespace BaiCuoiKy.Models
{
    public enum TrangThaiPhong
    {
        [Display(Name = "Đang trống")]
        DangTrong = 0,

        [Display(Name = "Đang xử lý")]
        DangXuLy = 1,

        [Display(Name = "Đã cho thuê")]
        DaChoThue = 2,

        [Display(Name = "Bản nháp")]
        Nhap = 3
    }
}