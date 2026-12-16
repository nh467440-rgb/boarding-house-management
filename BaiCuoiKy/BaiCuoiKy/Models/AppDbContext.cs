using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace BaiCuoiKy.Models
{
    public class AppDbContext : IdentityDbContext<ApplicationUser>
    {
        public AppDbContext(DbContextOptions<AppDbContext> options)
            : base(options)
        {
        }

        // ============================================================
        // DbSet
        // ============================================================

        public DbSet<Tro> Tros { get; set; }
        public DbSet<AnhPhong> AnhPhongs { get; set; }
        public DbSet<Review> Reviews { get; set; }
        public DbSet<Booking> Bookings { get; set; }
        public DbSet<Favorite> Favorites { get; set; }
        public DbSet<Notification> Notifications { get; set; }
        public DbSet<Category> Categories { get; set; }

        public DbSet<HopDong> HopDongs { get; set; }
        public DbSet<DichVu> DichVus { get; set; }
        public DbSet<TroDichVu> TroDichVus { get; set; }
        public DbSet<ChiSoDienNuoc> ChiSoDienNuocs { get; set; }
        public DbSet<HoaDon> HoaDons { get; set; }
        public DbSet<KhachThue> KhachThues { get; set; }
        public DbSet<CaiDatThanhToan> CaiDatThanhToans { get; set; }
        public DbSet<LichSuThanhToan> LichSuThanhToans { get; set; }
        public DbSet<ThongTinNhaTro> ThongTinNhaTros { get; set; }
        public DbSet<LichSuHoatDong> LichSuHoatDongs { get; set; }
        public DbSet<YeuCauLienHe> YeuCauLienHes { get; set; }
        public DbSet<YeuCauSuaChua> YeuCauSuaChuas { get; set; }
        public DbSet<ChatMessage> ChatMessages { get; set; }
        public DbSet<Conversation> Conversations { get; set; }
        public DbSet<Message> Messages { get; set; }
        public DbSet<SecurityEvent> SecurityEvents { get; set; }
        // ============================================================
        // OnModelCreating
        // ============================================================

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            // ========================================================
            // Tro
            // ========================================================
            modelBuilder.Entity<Tro>(entity =>
            {
                entity.HasKey(t => t.Id);

                entity.Property(t => t.TieuDe).IsRequired();
                entity.Property(t => t.MaPhong).HasMaxLength(50);
                entity.Property(t => t.MoTa);
                entity.Property(t => t.Gia).HasColumnType("decimal(18,2)");
                entity.Property(t => t.TienCoc).HasColumnType("decimal(18,2)");
                entity.Property(t => t.DienTich).IsRequired();
                entity.Property(t => t.NgayDang).IsRequired();
                entity.Property(t => t.TrangThai).IsRequired();
                entity.Property(t => t.IsDeleted).IsRequired();
                entity.Property(t => t.ViewCount).IsRequired();
                entity.Property(t => t.UserId).IsRequired().HasMaxLength(450);

                entity.HasOne(t => t.User)
                    .WithMany(u => u.Tros)
                    .HasForeignKey(t => t.UserId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(t => t.Category)
                    .WithMany(c => c.Tros)
                    .HasForeignKey(t => t.CategoryId)
                    .OnDelete(DeleteBehavior.SetNull);
            });

            // ========================================================
            // AnhPhong
            // ========================================================
            modelBuilder.Entity<AnhPhong>(entity =>
            {
                entity.HasKey(a => a.Id);
                entity.Property(a => a.Url).IsRequired();
                entity.Property(a => a.IsMain).IsRequired();

                entity.HasOne(a => a.Tro)
                    .WithMany(t => t.AnhPhongs)
                    .HasForeignKey(a => a.TroId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            // ========================================================
            // Booking
            // ========================================================
            modelBuilder.Entity<Booking>(entity =>
            {
                entity.HasKey(b => b.Id);
                entity.Property(b => b.TienCoc).HasColumnType("decimal(18,2)");
                entity.Property(b => b.HoTen).HasMaxLength(100);
                entity.Property(b => b.Email).HasMaxLength(100);
                entity.Property(b => b.SoDienThoai).HasMaxLength(20);
                entity.Property(b => b.SoCCCD).HasMaxLength(20);
                entity.Property(b => b.DiaChi).HasMaxLength(255);

                entity.HasOne(b => b.User)
                    .WithMany(u => u.Bookings)
                    .HasForeignKey(b => b.UserId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(b => b.Tro)
                    .WithMany(t => t.Bookings)
                    .HasForeignKey(b => b.TroId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            // ========================================================
            // YeuCauLienHe
            // ========================================================
            modelBuilder.Entity<YeuCauLienHe>(entity =>
            {
                entity.HasKey(y => y.Id);
                entity.Property(y => y.HoTen).IsRequired().HasMaxLength(100);
                entity.Property(y => y.Email).IsRequired().HasMaxLength(100);
                entity.Property(y => y.SoDienThoai).IsRequired().HasMaxLength(20);
                entity.Property(y => y.NoiDung).IsRequired();
                entity.Property(y => y.TrangThai).IsRequired().HasMaxLength(30);

                entity.HasOne(y => y.User)
                    .WithMany()
                    .HasForeignKey(y => y.UserId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(y => y.Tro)
                    .WithMany()
                    .HasForeignKey(y => y.TroId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            // ========================================================
            // Review
            // ========================================================
            modelBuilder.Entity<Review>(entity =>
            {
                entity.HasKey(r => r.Id);

                entity.HasOne(r => r.User)
                    .WithMany(u => u.Reviews)
                    .HasForeignKey(r => r.UserId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(r => r.Tro)
                    .WithMany(t => t.Reviews)
                    .HasForeignKey(r => r.TroId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            // ========================================================
            // Favorite
            // ========================================================
            modelBuilder.Entity<Favorite>(entity =>
            {
                entity.HasKey(f => new { f.UserId, f.TroId });

                entity.HasOne(f => f.User)
                    .WithMany(u => u.Favorites)
                    .HasForeignKey(f => f.UserId)
                    .OnDelete(DeleteBehavior.Cascade);

                entity.HasOne(f => f.Tro)
                    .WithMany(t => t.Favorites)
                    .HasForeignKey(f => f.TroId)
                    .OnDelete(DeleteBehavior.NoAction);
            });

            // ========================================================
            // Category
            // ========================================================
            modelBuilder.Entity<Category>(entity =>
            {
                entity.HasKey(c => c.Id);
                entity.Property(c => c.TenDanhMuc).IsRequired();
                entity.Property(c => c.TrangThai).IsRequired();
            });

            // ========================================================
            // DichVu
            // ========================================================
            modelBuilder.Entity<DichVu>(entity =>
            {
                entity.HasKey(d => d.Id);
                entity.Property(d => d.TenDichVu).IsRequired().HasMaxLength(100);
                entity.Property(d => d.DonViTinh).IsRequired().HasMaxLength(50);
                entity.Property(d => d.DonGia).HasColumnType("decimal(18,2)").IsRequired();
                entity.Property(d => d.TrangThai).IsRequired();

                entity.ToTable(t => t.HasCheckConstraint("CK_DichVu_DonGia", "\"DonGia\" >= 0"));
            });

            // ========================================================
            // TroDichVu
            // ========================================================
            modelBuilder.Entity<TroDichVu>(entity =>
            {
                entity.HasKey(tdv => tdv.Id);

                entity.HasIndex(tdv => new { tdv.TroId, tdv.DichVuId }).IsUnique();

                entity.HasOne(tdv => tdv.Tro)
                    .WithMany(t => t.TroDichVus)
                    .HasForeignKey(tdv => tdv.TroId)
                    .OnDelete(DeleteBehavior.Cascade);

                entity.HasOne(tdv => tdv.DichVu)
                    .WithMany()
                    .HasForeignKey(tdv => tdv.DichVuId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            // ========================================================
            // HopDong
            // ========================================================
            modelBuilder.Entity<HopDong>(entity =>
            {
                entity.HasKey(h => h.Id);
                entity.Property(h => h.UserId).IsRequired().HasMaxLength(450);
                entity.Property(h => h.TrangThai).IsRequired().HasMaxLength(50);
                entity.Property(h => h.NgayBatDau).IsRequired();
                entity.Property(h => h.NgayKetThuc).IsRequired();
                entity.Property(h => h.NgayTao).IsRequired();
                entity.Property(h => h.GiaThueHangThang).HasColumnType("decimal(18,2)");
                entity.Property(h => h.TienCoc).HasColumnType("decimal(18,2)");

                entity.HasIndex(h => h.BookingId).IsUnique();

                entity.HasOne(h => h.Booking)
                    .WithOne()
                    .HasForeignKey<HopDong>(h => h.BookingId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(h => h.Tro)
                    .WithMany()
                    .HasForeignKey(h => h.TroId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(h => h.User)
                    .WithMany()
                    .HasForeignKey(h => h.UserId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.ToTable(t =>
                {
                    t.HasCheckConstraint("CK_HopDong_NgayKetThuc", "\"NgayKetThuc\" > \"NgayBatDau\"");
                    t.HasCheckConstraint("CK_HopDong_GiaThueHangThang", "\"GiaThueHangThang\" >= 0");
                    t.HasCheckConstraint("CK_HopDong_TienCoc", "\"TienCoc\" >= 0");
                    t.HasCheckConstraint("CK_HopDong_TrangThai", "\"TrangThai\" IN ('DangHieuLuc', 'SapHetHan', 'DaKetThuc')");
                });
            });

            // ========================================================
            // ChiSoDienNuoc
            // ========================================================
            modelBuilder.Entity<ChiSoDienNuoc>(entity =>
            {
                entity.HasKey(c => c.Id);
                entity.Property(c => c.TroId).IsRequired();
                entity.Property(c => c.Thang).IsRequired();
                entity.Property(c => c.Nam).IsRequired();
                entity.Property(c => c.ChiSoDienCu).IsRequired();
                entity.Property(c => c.ChiSoDienMoi).IsRequired();
                entity.Property(c => c.DienTieuThu).IsRequired();
                entity.Property(c => c.ChiSoNuocCu).IsRequired();
                entity.Property(c => c.ChiSoNuocMoi).IsRequired();
                entity.Property(c => c.NuocTieuThu).IsRequired();
                entity.Property(c => c.NgayNhap).IsRequired();

                entity.HasOne(c => c.Tro)
                    .WithMany()
                    .HasForeignKey(c => c.TroId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasIndex(c => new { c.TroId, c.Thang, c.Nam }).IsUnique();

                entity.ToTable(t =>
                {
                    t.HasCheckConstraint("CK_ChiSoDienNuoc_Thang", "\"Thang\" >= 1 AND \"Thang\" <= 12");
                    t.HasCheckConstraint("CK_ChiSoDienNuoc_Nam", "\"Nam\" >= 2000 AND \"Nam\" <= 2100");
                    t.HasCheckConstraint("CK_ChiSoDienNuoc_Dien", "\"ChiSoDienMoi\" >= \"ChiSoDienCu\"");
                    t.HasCheckConstraint("CK_ChiSoDienNuoc_Nuoc", "\"ChiSoNuocMoi\" >= \"ChiSoNuocCu\"");
                    t.HasCheckConstraint("CK_ChiSoDienNuoc_TieuThu", "\"DienTieuThu\" >= 0 AND \"NuocTieuThu\" >= 0");
                });
            });

            // ========================================================
            // HoaDon
            // ========================================================
            modelBuilder.Entity<HoaDon>(entity =>
            {
                entity.HasKey(h => h.Id);
                entity.Property(h => h.UserId).IsRequired().HasMaxLength(450);
                entity.Property(h => h.Thang).IsRequired();
                entity.Property(h => h.Nam).IsRequired();
                entity.Property(h => h.TienPhong).HasColumnType("decimal(18,2)").IsRequired();
                entity.Property(h => h.TienDien).HasColumnType("decimal(18,2)").IsRequired();
                entity.Property(h => h.TienNuoc).HasColumnType("decimal(18,2)").IsRequired();
                entity.Property(h => h.TienDichVuKhac).HasColumnType("decimal(18,2)").IsRequired();
                entity.Property(h => h.TongTien).HasColumnType("decimal(18,2)").IsRequired();
                entity.Property(h => h.TrangThai).IsRequired().HasMaxLength(50);
                entity.Property(h => h.NgayLap).IsRequired();

                entity.HasOne(h => h.Tro)
                    .WithMany()
                    .HasForeignKey(h => h.TroId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(h => h.User)
                    .WithMany()
                    .HasForeignKey(h => h.UserId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(h => h.HopDong)
                    .WithMany()
                    .HasForeignKey(h => h.HopDongId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(h => h.ChiSoDienNuoc)
                    .WithMany()
                    .HasForeignKey(h => h.ChiSoDienNuocId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasIndex(h => new { h.TroId, h.Thang, h.Nam }).IsUnique();

                entity.ToTable(t =>
                {
                    t.HasCheckConstraint("CK_HoaDon_Thang", "\"Thang\" >= 1 AND \"Thang\" <= 12");
                    t.HasCheckConstraint("CK_HoaDon_Nam", "\"Nam\" >= 2000 AND \"Nam\" <= 2100");
                    t.HasCheckConstraint("CK_HoaDon_Tien", "\"TienPhong\" >= 0 AND \"TienDien\" >= 0 AND \"TienNuoc\" >= 0 AND \"TienDichVuKhac\" >= 0 AND \"TongTien\" >= 0");
                    t.HasCheckConstraint("CK_HoaDon_TrangThai", "\"TrangThai\" IN ('ChuaThanhToan', 'ChoXacNhan', 'DaThanhToan', 'QuaHan')");
                });
            });

            // ========================================================
            // KhachThue
            // ========================================================
            modelBuilder.Entity<KhachThue>()
                .HasIndex(k => k.SoCCCD)
                .IsUnique();

            modelBuilder.Entity<KhachThue>()
                .HasIndex(k => k.UserId)
                .IsUnique();

            // ========================================================
            // CaiDatThanhToan
            // ========================================================
            modelBuilder.Entity<CaiDatThanhToan>(entity =>
            {
                entity.HasKey(c => c.Id);
                entity.Property(c => c.TenNganHang).IsRequired().HasMaxLength(100);
                entity.Property(c => c.MaNganHang).IsRequired().HasMaxLength(50);
                entity.Property(c => c.SoTaiKhoan).IsRequired().HasMaxLength(50);
                entity.Property(c => c.TenChuTaiKhoan).IsRequired().HasMaxLength(150);
            });

            // ========================================================
            // LichSuThanhToan
            // ========================================================
            modelBuilder.Entity<LichSuThanhToan>(entity =>
            {
                entity.HasKey(l => l.Id);
                entity.Property(l => l.SoTien).HasColumnType("decimal(18,2)").IsRequired();
                entity.Property(l => l.PhuongThuc).IsRequired().HasMaxLength(50);
                entity.Property(l => l.LoaiGiaoDich).IsRequired().HasMaxLength(50).HasDefaultValue("HoaDon");
                entity.Property(l => l.MaGiaoDich).HasMaxLength(100);
                entity.Property(l => l.NoiDungChuyenKhoan).HasMaxLength(300);

                entity.HasOne(l => l.HoaDon)
                    .WithMany(h => h.LichSuThanhToans)
                    .HasForeignKey(l => l.HoaDonId)
                    .OnDelete(DeleteBehavior.SetNull);

                entity.HasOne(l => l.YeuCauSuaChua)
                    .WithMany()
                    .HasForeignKey(l => l.YeuCauSuaChuaId)
                    .OnDelete(DeleteBehavior.SetNull);

                entity.HasOne(l => l.NguoiXacNhan)
                    .WithMany()
                    .HasForeignKey(l => l.NguoiXacNhanId)
                    .OnDelete(DeleteBehavior.SetNull);
            });

            // ========================================================
            // ThongTinNhaTro
            // ========================================================
            modelBuilder.Entity<ThongTinNhaTro>(entity =>
            {
                entity.HasKey(t => t.Id);
                entity.Property(t => t.TenNhaTro).IsRequired().HasMaxLength(150);
                entity.Property(t => t.TenChuTro).IsRequired().HasMaxLength(150);
                entity.Property(t => t.SoDienThoai).IsRequired().HasMaxLength(20);
                entity.Property(t => t.Email).HasMaxLength(150);
                entity.Property(t => t.DiaChi).IsRequired().HasMaxLength(300);
                entity.Property(t => t.GhiChuHoaDon).HasMaxLength(500);
                entity.Property(t => t.DangSuDung).IsRequired();
                entity.Property(t => t.NgayCapNhat).IsRequired();
            });

            // ========================================================
            // YeuCauSuaChua
            // ========================================================
            modelBuilder.Entity<YeuCauSuaChua>(entity =>
            {
                entity.HasKey(y => y.Id);
                entity.Property(y => y.TieuDe).IsRequired().HasMaxLength(150);
                entity.Property(y => y.NoiDung).IsRequired();
                entity.Property(y => y.GhiChuAdmin).HasMaxLength(500);
                entity.Property(y => y.ChiPhiSuaChua).HasColumnType("decimal(18,2)");
                entity.Property(y => y.CanKhachThanhToan).IsRequired();
                entity.Property(y => y.TrangThai).IsRequired().HasMaxLength(50);
                entity.Property(y => y.NgayGui).IsRequired();
                entity.Property(y => y.UserId).IsRequired().HasMaxLength(450);

                entity.HasOne(y => y.Tro)
                    .WithMany()
                    .HasForeignKey(y => y.TroId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(y => y.KhachThue)
                    .WithMany()
                    .HasForeignKey(y => y.KhachThueId)
                    .OnDelete(DeleteBehavior.SetNull);

                entity.HasOne(y => y.User)
                    .WithMany()
                    .HasForeignKey(y => y.UserId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.ToTable(t =>
                {
                    t.HasCheckConstraint("CK_YeuCauSuaChua_ChiPhi", "\"ChiPhiSuaChua\" >= 0");
                    t.HasCheckConstraint("CK_YeuCauSuaChua_TrangThai", "\"TrangThai\" IN ('Moi', 'DaTiepNhan', 'ChoKhachThanhToan', 'ChoXacNhanThanhToan', 'DaThanhToan', 'HoanThanh', 'Huy')");
                });
            });

            // ========================================================
            // ChatMessage
            // ========================================================
            modelBuilder.Entity<ChatMessage>(entity =>
            {
                entity.HasKey(c => c.Id);
                entity.Property(c => c.UserId).IsRequired().HasMaxLength(450);
                entity.Property(c => c.NoiDung).IsRequired().HasMaxLength(1000);
                entity.Property(c => c.NguoiGui).IsRequired().HasMaxLength(30);
                entity.Property(c => c.DaDoc).IsRequired();
                entity.Property(c => c.NgayGui).IsRequired();

                entity.HasOne(c => c.User)
                    .WithMany()
                    .HasForeignKey(c => c.UserId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(c => c.Tro)
                    .WithMany()
                    .HasForeignKey(c => c.TroId)
                    .OnDelete(DeleteBehavior.SetNull);

                entity.HasOne(c => c.KhachThue)
                    .WithMany()
                    .HasForeignKey(c => c.KhachThueId)
                    .OnDelete(DeleteBehavior.SetNull);

                entity.HasIndex(c => new { c.UserId, c.NgayGui });

                entity.ToTable(t => t.HasCheckConstraint("CK_ChatMessage_NguoiGui", "\"NguoiGui\" IN ('KhachThue', 'Admin')"));
            });

            // ========================================================
            // LichSuHoatDong
            // ========================================================
            modelBuilder.Entity<LichSuHoatDong>(entity =>
            {
                entity.HasKey(l => l.Id);
                entity.Property(l => l.LoaiHoatDong).IsRequired().HasMaxLength(80);
                entity.Property(l => l.NoiDung).IsRequired().HasMaxLength(500);
                entity.Property(l => l.Link).HasMaxLength(250);
                entity.Property(l => l.NguoiThucHienId).HasMaxLength(450);
                entity.Property(l => l.TenNguoiThucHien).HasMaxLength(150);
                entity.Property(l => l.ThoiGian).IsRequired();
            });
        }
    }
}