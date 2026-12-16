using BaiCuoiKy.Models;
using BaiCuoiKy.Models.ViewModel;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BaiCuoiKy.ViewComponents
{
    public class AdminNotificationViewComponent : ViewComponent
    {
        private readonly AppDbContext _context;

        public AdminNotificationViewComponent(AppDbContext context)
        {
            _context = context;
        }

        public async Task<IViewComponentResult> InvokeAsync()
        {
            var now = DateTime.Now;
            var sapHetHan = now.AddDays(30);
            var thang = now.Month;
            var nam = now.Year;

            var phongDangThueIds = await _context.KhachThues
                .Where(k => k.TrangThai == "DangThue" && k.TroId != null)
                .Select(k => k.TroId!.Value)
                .Distinct()
                .ToListAsync();

            var phongDaCoHoaDon = await _context.HoaDons
                .Where(h => h.Thang == thang && h.Nam == nam)
                .Select(h => h.TroId)
                .Distinct()
                .ToListAsync();

            var phongDaNhapChiSo = await _context.ChiSoDienNuocs
                .Where(c => c.Thang == thang && c.Nam == nam)
                .Select(c => c.TroId)
                .Distinct()
                .ToListAsync();

            var yeuCauThueMoi = await _context.Bookings.CountAsync(b => b.TrangThai == "ChoDuyet");
            var yeuCauLienHeMoi = await _context.YeuCauLienHes.CountAsync(y => y.TrangThai == "Moi");

            var model = new AdminNotificationViewModel
            {
                HoaDonChoXacNhan = await _context.HoaDons.CountAsync(h => h.TrangThai == "ChoXacNhan"),
                HoaDonCanThanhToan = await _context.HoaDons.CountAsync(h => h.TrangThai == "QuaHan" || h.TrangThai == "ChuaThanhToan"),
                HopDongSapHetHan = await _context.HopDongs.CountAsync(h =>
                    h.NgayKetThuc != null &&
                    h.NgayKetThuc >= now.Date &&
                    h.NgayKetThuc <= sapHetHan.Date &&
                    h.TrangThai != "DaKetThuc"),
                PhongTrong = await _context.Tros.CountAsync(t => t.TrangThai == TrangThaiPhong.DangTrong),
                PhongChuaCoHoaDon = phongDangThueIds.Except(phongDaCoHoaDon).Count(),
                PhongChuaNhapChiSo = phongDangThueIds.Except(phongDaNhapChiSo).Count(),
                YeuCauSuaChuaMoi = await _context.YeuCauSuaChuas.CountAsync(y => y.TrangThai == "Moi"),
                YeuCauSuaChuaChoXacNhan = await _context.YeuCauSuaChuas.CountAsync(y => y.TrangThai == "ChoXacNhanThanhToan"),
                ChatChuaDoc = await _context.ChatMessages.CountAsync(m => m.NguoiGui == "KhachThue" && !m.DaDoc)
            };



            if (model.ChatChuaDoc > 0)
            {
                model.Items.Add(new AdminNotificationItem
                {
                    TieuDe = "Tin nhắn hỗ trợ mới",
                    NoiDung = $"Có {model.ChatChuaDoc} tin nhắn khách thuê chưa đọc.",
                    Icon = "fa-comments",
                    Mau = "primary",
                    Link = "/AdminChat",
                    ThoiGian = now
                });
            }


            if (model.YeuCauSuaChuaMoi > 0)
            {
                model.Items.Add(new AdminNotificationItem
                {
                    TieuDe = "Yêu cầu sửa chữa mới",
                    NoiDung = $"Có {model.YeuCauSuaChuaMoi} yêu cầu sửa chữa mới cần tiếp nhận.",
                    Icon = "fa-screwdriver-wrench",
                    Mau = "warning",
                    Link = "/AdminSuaChua?trangThai=Moi",
                    ThoiGian = now
                });
            }

            if (model.YeuCauSuaChuaChoXacNhan > 0)
            {
                model.Items.Add(new AdminNotificationItem
                {
                    TieuDe = "Sửa chữa chờ xác nhận thanh toán",
                    NoiDung = $"Có {model.YeuCauSuaChuaChoXacNhan} yêu cầu sửa chữa khách đã báo thanh toán.",
                    Icon = "fa-money-check-dollar",
                    Mau = "danger",
                    Link = "/AdminSuaChua?trangThai=ChoXacNhanThanhToan",
                    ThoiGian = now
                });
            }

            if (yeuCauThueMoi > 0)
            {
                model.Items.Add(new AdminNotificationItem
                {
                    TieuDe = "Yêu cầu thuê phòng mới",
                    NoiDung = $"Có {yeuCauThueMoi} yêu cầu thuê phòng đang chờ duyệt.",
                    Icon = "fa-clipboard-check",
                    Mau = "warning",
                    Link = "/Admin/Dashboard?section=bookings",
                    ThoiGian = now
                });
            }

            if (yeuCauLienHeMoi > 0)
            {
                model.Items.Add(new AdminNotificationItem
                {
                    TieuDe = "Yêu cầu liên hệ mới",
                    NoiDung = $"Có {yeuCauLienHeMoi} khách đang cần tư vấn thêm.",
                    Icon = "fa-headset",
                    Mau = "info",
                    Link = "/Admin/Dashboard?section=contacts",
                    ThoiGian = now
                });
            }

            if (model.HoaDonChoXacNhan > 0)
            {
                model.Items.Add(new AdminNotificationItem
                {
                    TieuDe = "Hóa đơn chờ xác nhận",
                    NoiDung = $"Có {model.HoaDonChoXacNhan} hóa đơn khách đã báo thanh toán.",
                    Icon = "fa-money-check-dollar",
                    Mau = "warning",
                    Link = "/AdminHoaDon?trangThai=ChoXacNhan",
                    ThoiGian = now
                });
            }

            if (model.HoaDonCanThanhToan > 0)
            {
                model.Items.Add(new AdminNotificationItem
                {
                    TieuDe = "Hóa đơn cần thu",
                    NoiDung = $"Có {model.HoaDonCanThanhToan} hóa đơn chưa thanh toán hoặc quá hạn.",
                    Icon = "fa-file-invoice-dollar",
                    Mau = "danger",
                    Link = "/AdminHoaDon?trangThai=CanThanhToan",
                    ThoiGian = now
                });
            }

            if (model.PhongChuaNhapChiSo > 0)
            {
                model.Items.Add(new AdminNotificationItem
                {
                    TieuDe = "Chưa nhập chỉ số điện nước",
                    NoiDung = $"Có {model.PhongChuaNhapChiSo} phòng đang thuê chưa nhập chỉ số tháng {thang}/{nam}.",
                    Icon = "fa-gauge-high",
                    Mau = "info",
                    Link = $"/AdminThuTien?canhBao=ChuaNhapChiSo&thang={thang}&nam={nam}",
                    ThoiGian = now
                });
            }

            if (model.PhongChuaCoHoaDon > 0)
            {
                model.Items.Add(new AdminNotificationItem
                {
                    TieuDe = "Chưa tạo hóa đơn tháng này",
                    NoiDung = $"Có {model.PhongChuaCoHoaDon} phòng đang thuê chưa có hóa đơn tháng {thang}/{nam}.",
                    Icon = "fa-circle-plus",
                    Mau = "primary",
                    Link = $"/AdminThuTien?canhBao=ChuaCoHoaDon&thang={thang}&nam={nam}",
                    ThoiGian = now
                });
            }

            if (model.HopDongSapHetHan > 0)
            {
                model.Items.Add(new AdminNotificationItem
                {
                    TieuDe = "Hợp đồng sắp hết hạn",
                    NoiDung = $"Có {model.HopDongSapHetHan} hợp đồng sẽ hết hạn trong 30 ngày tới.",
                    Icon = "fa-file-signature",
                    Mau = "info",
                    Link = "/AdminHopDong?canhBao=SapHetHan",
                    ThoiGian = now
                });
            }

            if (model.PhongTrong > 0)
            {
                model.Items.Add(new AdminNotificationItem
                {
                    TieuDe = "Phòng còn trống",
                    NoiDung = $"Hiện còn {model.PhongTrong} phòng trống có thể cho thuê.",
                    Icon = "fa-door-open",
                    Mau = "success",
                    Link = "/Admin/Dashboard?section=rooms&status=0",
                    ThoiGian = now
                });
            }

            return View(model);
        }
    }
}
