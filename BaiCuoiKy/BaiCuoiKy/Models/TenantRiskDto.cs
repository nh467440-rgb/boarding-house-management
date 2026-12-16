namespace BaiCuoiKy.Models
{
    public class TenantRiskDto
    {
        public int KhachThueId { get; set; }
        public string HoTen { get; set; } = string.Empty;
        public string SoDienThoai { get; set; } = string.Empty;
        public string MaPhong { get; set; } = string.Empty;
        public string TenPhong { get; set; } = string.Empty;
        public decimal TienCoc { get; set; }
        public decimal TongNo { get; set; }
        public int SoLanTreHan { get; set; }
        public int SoLanBaoHong { get; set; }
        public decimal TyLeNoTrenCoc { get; set; }
        public decimal DiemTinDung { get; set; }

        public string HangRuiRo => DiemTinDung switch
        {
            >= 80 => "A",
            >= 50 => "B",
            _ => "C"
        };
    }
}
