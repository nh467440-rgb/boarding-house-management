namespace BaiCuoiKy.Models.ViewModel
{
    public class AdminNotificationViewModel
    {
        public int TongThongBao =>
            HoaDonChoXacNhan + HoaDonCanThanhToan + HopDongSapHetHan + PhongChuaCoHoaDon + PhongChuaNhapChiSo + YeuCauSuaChuaMoi + YeuCauSuaChuaChoXacNhan + ChatChuaDoc;

        public int HoaDonChoXacNhan { get; set; }
        public int HoaDonCanThanhToan { get; set; }
        public int HopDongSapHetHan { get; set; }
        public int PhongTrong { get; set; }
        public int PhongChuaCoHoaDon { get; set; }
        public int PhongChuaNhapChiSo { get; set; }
        public int YeuCauSuaChuaMoi { get; set; }
        public int YeuCauSuaChuaChoXacNhan { get; set; }
        public int ChatChuaDoc { get; set; }

        public List<AdminNotificationItem> Items { get; set; } = new();
    }

    public class AdminNotificationItem
    {
        public string TieuDe { get; set; } = string.Empty;
        public string NoiDung { get; set; } = string.Empty;
        public string Icon { get; set; } = "fa-bell";
        public string Mau { get; set; } = "primary";
        public string Link { get; set; } = "#";
        public DateTime? ThoiGian { get; set; }
    }
}
