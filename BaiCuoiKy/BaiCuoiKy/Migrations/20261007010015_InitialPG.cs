using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace BaiCuoiKy.Migrations
{
    /// <inheritdoc />
    public partial class InitialPG : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "AspNetRoles",
                columns: table => new
                {
                    Id = table.Column<string>(type: "text", nullable: false),
                    Name = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    NormalizedName = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    ConcurrencyStamp = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AspNetRoles", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "AspNetUsers",
                columns: table => new
                {
                    Id = table.Column<string>(type: "text", nullable: false),
                    FullName = table.Column<string>(type: "text", nullable: true),
                    Address = table.Column<string>(type: "text", nullable: true),
                    UserName = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    NormalizedUserName = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    Email = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    NormalizedEmail = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    EmailConfirmed = table.Column<bool>(type: "boolean", nullable: false),
                    PasswordHash = table.Column<string>(type: "text", nullable: true),
                    SecurityStamp = table.Column<string>(type: "text", nullable: true),
                    ConcurrencyStamp = table.Column<string>(type: "text", nullable: true),
                    PhoneNumber = table.Column<string>(type: "text", nullable: true),
                    PhoneNumberConfirmed = table.Column<bool>(type: "boolean", nullable: false),
                    TwoFactorEnabled = table.Column<bool>(type: "boolean", nullable: false),
                    LockoutEnd = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    LockoutEnabled = table.Column<bool>(type: "boolean", nullable: false),
                    AccessFailedCount = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AspNetUsers", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "CaiDatThanhToans",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    TenNganHang = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    MaNganHang = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    SoTaiKhoan = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    TenChuTaiKhoan = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    GhiChu = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true),
                    DangSuDung = table.Column<bool>(type: "boolean", nullable: false),
                    NgayCapNhat = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CaiDatThanhToans", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Categories",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    TenDanhMuc = table.Column<string>(type: "text", nullable: false),
                    MoTa = table.Column<string>(type: "text", nullable: true),
                    TrangThai = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Categories", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "DichVus",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    TenDichVu = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    DonViTinh = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    DonGia = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    TrangThai = table.Column<bool>(type: "boolean", nullable: false),
                    TrangThaiDichVu = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DichVus", x => x.Id);
                    table.CheckConstraint("CK_DichVu_DonGia", "\"DonGia\" >= 0");
                });

            migrationBuilder.CreateTable(
                name: "LichSuHoatDongs",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    LoaiHoatDong = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    NoiDung = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    Link = table.Column<string>(type: "character varying(250)", maxLength: 250, nullable: true),
                    NguoiThucHienId = table.Column<string>(type: "character varying(450)", maxLength: 450, nullable: true),
                    TenNguoiThucHien = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: true),
                    ThoiGian = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LichSuHoatDongs", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Notifications",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    UserId = table.Column<string>(type: "text", nullable: false),
                    Message = table.Column<string>(type: "text", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    IsRead = table.Column<bool>(type: "boolean", nullable: false),
                    Url = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Notifications", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ThongTinNhaTros",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    TenNhaTro = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    TenChuTro = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    SoDienThoai = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Email = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: true),
                    DiaChi = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    GhiChuHoaDon = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    DangSuDung = table.Column<bool>(type: "boolean", nullable: false),
                    NgayCapNhat = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ThongTinNhaTros", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "AspNetRoleClaims",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    RoleId = table.Column<string>(type: "text", nullable: false),
                    ClaimType = table.Column<string>(type: "text", nullable: true),
                    ClaimValue = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AspNetRoleClaims", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AspNetRoleClaims_AspNetRoles_RoleId",
                        column: x => x.RoleId,
                        principalTable: "AspNetRoles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "AspNetUserClaims",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    UserId = table.Column<string>(type: "text", nullable: false),
                    ClaimType = table.Column<string>(type: "text", nullable: true),
                    ClaimValue = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AspNetUserClaims", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AspNetUserClaims_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "AspNetUserLogins",
                columns: table => new
                {
                    LoginProvider = table.Column<string>(type: "text", nullable: false),
                    ProviderKey = table.Column<string>(type: "text", nullable: false),
                    ProviderDisplayName = table.Column<string>(type: "text", nullable: true),
                    UserId = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AspNetUserLogins", x => new { x.LoginProvider, x.ProviderKey });
                    table.ForeignKey(
                        name: "FK_AspNetUserLogins_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "AspNetUserRoles",
                columns: table => new
                {
                    UserId = table.Column<string>(type: "text", nullable: false),
                    RoleId = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AspNetUserRoles", x => new { x.UserId, x.RoleId });
                    table.ForeignKey(
                        name: "FK_AspNetUserRoles_AspNetRoles_RoleId",
                        column: x => x.RoleId,
                        principalTable: "AspNetRoles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_AspNetUserRoles_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "AspNetUserTokens",
                columns: table => new
                {
                    UserId = table.Column<string>(type: "text", nullable: false),
                    LoginProvider = table.Column<string>(type: "text", nullable: false),
                    Name = table.Column<string>(type: "text", nullable: false),
                    Value = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AspNetUserTokens", x => new { x.UserId, x.LoginProvider, x.Name });
                    table.ForeignKey(
                        name: "FK_AspNetUserTokens_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Tros",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    TieuDe = table.Column<string>(type: "text", nullable: false),
                    MaPhong = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    MoTa = table.Column<string>(type: "text", nullable: false),
                    Gia = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    TienCoc = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    DienTich = table.Column<double>(type: "double precision", nullable: false),
                    NgayDang = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    TrangThai = table.Column<int>(type: "integer", nullable: false),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                    ViewCount = table.Column<int>(type: "integer", nullable: false),
                    UserId = table.Column<string>(type: "character varying(450)", maxLength: 450, nullable: false),
                    CategoryId = table.Column<int>(type: "integer", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Tros", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Tros_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Tros_Categories_CategoryId",
                        column: x => x.CategoryId,
                        principalTable: "Categories",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "AnhPhongs",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Url = table.Column<string>(type: "text", nullable: false),
                    IsMain = table.Column<bool>(type: "boolean", nullable: false),
                    TroId = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AnhPhongs", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AnhPhongs_Tros_TroId",
                        column: x => x.TroId,
                        principalTable: "Tros",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Bookings",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    NgayDat = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    NgayNhan = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    TrangThai = table.Column<string>(type: "text", nullable: false),
                    TienCoc = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    HoTen = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    Email = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    SoDienThoai = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    SoCCCD = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    DiaChi = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true),
                    GhiChu = table.Column<string>(type: "text", nullable: true),
                    LyDoTuChoi = table.Column<string>(type: "text", nullable: true),
                    NgayDuyet = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    UserId = table.Column<string>(type: "text", nullable: false),
                    TroId = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Bookings", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Bookings_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Bookings_Tros_TroId",
                        column: x => x.TroId,
                        principalTable: "Tros",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ChiSoDienNuocs",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    TroId = table.Column<int>(type: "integer", nullable: false),
                    Thang = table.Column<int>(type: "integer", nullable: false),
                    Nam = table.Column<int>(type: "integer", nullable: false),
                    ChiSoDienCu = table.Column<int>(type: "integer", nullable: false),
                    ChiSoDienMoi = table.Column<int>(type: "integer", nullable: false),
                    DienTieuThu = table.Column<int>(type: "integer", nullable: false),
                    ChiSoNuocCu = table.Column<int>(type: "integer", nullable: false),
                    ChiSoNuocMoi = table.Column<int>(type: "integer", nullable: false),
                    NuocTieuThu = table.Column<int>(type: "integer", nullable: false),
                    NgayNhap = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ChiSoDienNuocs", x => x.Id);
                    table.CheckConstraint("CK_ChiSoDienNuoc_Dien", "\"ChiSoDienMoi\" >= \"ChiSoDienCu\"");
                    table.CheckConstraint("CK_ChiSoDienNuoc_Nam", "\"Nam\" >= 2000 AND \"Nam\" <= 2100");
                    table.CheckConstraint("CK_ChiSoDienNuoc_Nuoc", "\"ChiSoNuocMoi\" >= \"ChiSoNuocCu\"");
                    table.CheckConstraint("CK_ChiSoDienNuoc_Thang", "\"Thang\" >= 1 AND \"Thang\" <= 12");
                    table.CheckConstraint("CK_ChiSoDienNuoc_TieuThu", "\"DienTieuThu\" >= 0 AND \"NuocTieuThu\" >= 0");
                    table.ForeignKey(
                        name: "FK_ChiSoDienNuocs_Tros_TroId",
                        column: x => x.TroId,
                        principalTable: "Tros",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Favorites",
                columns: table => new
                {
                    UserId = table.Column<string>(type: "text", nullable: false),
                    TroId = table.Column<int>(type: "integer", nullable: false),
                    Id = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Favorites", x => new { x.UserId, x.TroId });
                    table.ForeignKey(
                        name: "FK_Favorites_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_Favorites_Tros_TroId",
                        column: x => x.TroId,
                        principalTable: "Tros",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "KhachThues",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    MaKhachThue = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    HoTen = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    SoCCCD = table.Column<string>(type: "character varying(12)", maxLength: 12, nullable: false),
                    SoDienThoai = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    Email = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    TroId = table.Column<int>(type: "integer", nullable: true),
                    NgayVaoO = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    TrangThai = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    UserId = table.Column<string>(type: "text", nullable: false),
                    TienCocYeuCau = table.Column<decimal>(type: "numeric", nullable: false),
                    TienCocDaThu = table.Column<decimal>(type: "numeric", nullable: false),
                    NgayThuCoc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    TrangThaiCoc = table.Column<string>(type: "text", nullable: false),
                    TienKhauTruCoc = table.Column<decimal>(type: "numeric", nullable: false),
                    TienHoanCoc = table.Column<decimal>(type: "numeric", nullable: false),
                    NgayRoiDi = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    GhiChuCoc = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_KhachThues", x => x.Id);
                    table.ForeignKey(
                        name: "FK_KhachThues_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_KhachThues_Tros_TroId",
                        column: x => x.TroId,
                        principalTable: "Tros",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "Reviews",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Rating = table.Column<int>(type: "integer", nullable: false),
                    Comment = table.Column<string>(type: "text", nullable: false),
                    NgayDanhGia = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UserId = table.Column<string>(type: "text", nullable: false),
                    TroId = table.Column<int>(type: "integer", nullable: false),
                    IsHidden = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Reviews", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Reviews_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Reviews_Tros_TroId",
                        column: x => x.TroId,
                        principalTable: "Tros",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "TroDichVus",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    TroId = table.Column<int>(type: "integer", nullable: false),
                    DichVuId = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TroDichVus", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TroDichVus_DichVus_DichVuId",
                        column: x => x.DichVuId,
                        principalTable: "DichVus",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TroDichVus_Tros_TroId",
                        column: x => x.TroId,
                        principalTable: "Tros",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "YeuCauLienHes",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    UserId = table.Column<string>(type: "text", nullable: false),
                    TroId = table.Column<int>(type: "integer", nullable: false),
                    HoTen = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Email = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    SoDienThoai = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    NoiDung = table.Column<string>(type: "text", nullable: false),
                    TrangThai = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    GhiChuAdmin = table.Column<string>(type: "text", nullable: true),
                    NgayGui = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    NgayXuLy = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_YeuCauLienHes", x => x.Id);
                    table.ForeignKey(
                        name: "FK_YeuCauLienHes_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_YeuCauLienHes_Tros_TroId",
                        column: x => x.TroId,
                        principalTable: "Tros",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ChatMessages",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    UserId = table.Column<string>(type: "character varying(450)", maxLength: 450, nullable: false),
                    TroId = table.Column<int>(type: "integer", nullable: true),
                    KhachThueId = table.Column<int>(type: "integer", nullable: true),
                    NoiDung = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    NguoiGui = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    DaDoc = table.Column<bool>(type: "boolean", nullable: false),
                    NgayGui = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ChatMessages", x => x.Id);
                    table.CheckConstraint("CK_ChatMessage_NguoiGui", "\"NguoiGui\" IN ('KhachThue', 'Admin')");
                    table.ForeignKey(
                        name: "FK_ChatMessages_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ChatMessages_KhachThues_KhachThueId",
                        column: x => x.KhachThueId,
                        principalTable: "KhachThues",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_ChatMessages_Tros_TroId",
                        column: x => x.TroId,
                        principalTable: "Tros",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "HopDongs",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    SoHopDong = table.Column<string>(type: "text", nullable: false),
                    TroId = table.Column<int>(type: "integer", nullable: false),
                    KhachThueId = table.Column<int>(type: "integer", nullable: true),
                    UserId = table.Column<string>(type: "character varying(450)", maxLength: 450, nullable: false),
                    GiaThueHangThang = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    TienCoc = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    TienCocDaThu = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    NgayThuCoc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    TrangThaiCoc = table.Column<string>(type: "text", nullable: false),
                    NgayBatDau = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    NgayKetThuc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    NgayTao = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    TrangThai = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    DieuKhoan = table.Column<string>(type: "text", nullable: true),
                    GhiChu = table.Column<string>(type: "text", nullable: true),
                    BookingId = table.Column<int>(type: "integer", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_HopDongs", x => x.Id);
                    table.CheckConstraint("CK_HopDong_GiaThueHangThang", "\"GiaThueHangThang\" >= 0");
                    table.CheckConstraint("CK_HopDong_NgayKetThuc", "\"NgayKetThuc\" > \"NgayBatDau\"");
                    table.CheckConstraint("CK_HopDong_TienCoc", "\"TienCoc\" >= 0");
                    table.CheckConstraint("CK_HopDong_TrangThai", "\"TrangThai\" IN ('DangHieuLuc', 'SapHetHan', 'DaKetThuc')");
                    table.ForeignKey(
                        name: "FK_HopDongs_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_HopDongs_Bookings_BookingId",
                        column: x => x.BookingId,
                        principalTable: "Bookings",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_HopDongs_KhachThues_KhachThueId",
                        column: x => x.KhachThueId,
                        principalTable: "KhachThues",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_HopDongs_Tros_TroId",
                        column: x => x.TroId,
                        principalTable: "Tros",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "YeuCauSuaChuas",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    TroId = table.Column<int>(type: "integer", nullable: false),
                    KhachThueId = table.Column<int>(type: "integer", nullable: true),
                    UserId = table.Column<string>(type: "character varying(450)", maxLength: 450, nullable: false),
                    TieuDe = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    NoiDung = table.Column<string>(type: "text", nullable: false),
                    GhiChuAdmin = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    ChiPhiSuaChua = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    CanKhachThanhToan = table.Column<bool>(type: "boolean", nullable: false),
                    TrangThai = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    NgayGui = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    NgayTiepNhan = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    NgayBaoGia = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    NgayKhachGuiXacNhan = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    NgayXacNhanThanhToan = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    NgayHoanThanh = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_YeuCauSuaChuas", x => x.Id);
                    table.CheckConstraint("CK_YeuCauSuaChua_ChiPhi", "\"ChiPhiSuaChua\" >= 0");
                    table.CheckConstraint("CK_YeuCauSuaChua_TrangThai", "\"TrangThai\" IN ('Moi', 'DaTiepNhan', 'ChoKhachThanhToan', 'ChoXacNhanThanhToan', 'DaThanhToan', 'HoanThanh', 'Huy')");
                    table.ForeignKey(
                        name: "FK_YeuCauSuaChuas_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_YeuCauSuaChuas_KhachThues_KhachThueId",
                        column: x => x.KhachThueId,
                        principalTable: "KhachThues",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_YeuCauSuaChuas_Tros_TroId",
                        column: x => x.TroId,
                        principalTable: "Tros",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "HoaDons",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    TroId = table.Column<int>(type: "integer", nullable: false),
                    UserId = table.Column<string>(type: "character varying(450)", maxLength: 450, nullable: false),
                    HopDongId = table.Column<int>(type: "integer", nullable: true),
                    ChiSoDienNuocId = table.Column<int>(type: "integer", nullable: true),
                    Thang = table.Column<int>(type: "integer", nullable: false),
                    Nam = table.Column<int>(type: "integer", nullable: false),
                    TienPhong = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    TienDien = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    TienNuoc = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    TienDichVuKhac = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    TongTien = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    TrangThai = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    NgayLap = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    NgayThanhToan = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    GhiChu = table.Column<string>(type: "text", nullable: true),
                    NgayKhachGuiXacNhan = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    TuNgay = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    DenNgay = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_HoaDons", x => x.Id);
                    table.CheckConstraint("CK_HoaDon_Nam", "\"Nam\" >= 2000 AND \"Nam\" <= 2100");
                    table.CheckConstraint("CK_HoaDon_Thang", "\"Thang\" >= 1 AND \"Thang\" <= 12");
                    table.CheckConstraint("CK_HoaDon_Tien", "\"TienPhong\" >= 0 AND \"TienDien\" >= 0 AND \"TienNuoc\" >= 0 AND \"TienDichVuKhac\" >= 0 AND \"TongTien\" >= 0");
                    table.CheckConstraint("CK_HoaDon_TrangThai", "\"TrangThai\" IN ('ChuaThanhToan', 'ChoXacNhan', 'DaThanhToan', 'QuaHan')");
                    table.ForeignKey(
                        name: "FK_HoaDons_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_HoaDons_ChiSoDienNuocs_ChiSoDienNuocId",
                        column: x => x.ChiSoDienNuocId,
                        principalTable: "ChiSoDienNuocs",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_HoaDons_HopDongs_HopDongId",
                        column: x => x.HopDongId,
                        principalTable: "HopDongs",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_HoaDons_Tros_TroId",
                        column: x => x.TroId,
                        principalTable: "Tros",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "LichSuThanhToans",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    HoaDonId = table.Column<int>(type: "integer", nullable: true),
                    YeuCauSuaChuaId = table.Column<int>(type: "integer", nullable: true),
                    LoaiGiaoDich = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false, defaultValue: "HoaDon"),
                    MaGiaoDich = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    NoiDungChuyenKhoan = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    NgayThanhToan = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    SoTien = table.Column<decimal>(type: "numeric(18,2)", nullable: false),
                    PhuongThuc = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    NguoiXacNhanId = table.Column<string>(type: "character varying(450)", maxLength: 450, nullable: true),
                    GhiChu = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LichSuThanhToans", x => x.Id);
                    table.ForeignKey(
                        name: "FK_LichSuThanhToans_AspNetUsers_NguoiXacNhanId",
                        column: x => x.NguoiXacNhanId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_LichSuThanhToans_HoaDons_HoaDonId",
                        column: x => x.HoaDonId,
                        principalTable: "HoaDons",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_LichSuThanhToans_YeuCauSuaChuas_YeuCauSuaChuaId",
                        column: x => x.YeuCauSuaChuaId,
                        principalTable: "YeuCauSuaChuas",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AnhPhongs_TroId",
                table: "AnhPhongs",
                column: "TroId");

            migrationBuilder.CreateIndex(
                name: "IX_AspNetRoleClaims_RoleId",
                table: "AspNetRoleClaims",
                column: "RoleId");

            migrationBuilder.CreateIndex(
                name: "RoleNameIndex",
                table: "AspNetRoles",
                column: "NormalizedName",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AspNetUserClaims_UserId",
                table: "AspNetUserClaims",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_AspNetUserLogins_UserId",
                table: "AspNetUserLogins",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_AspNetUserRoles_RoleId",
                table: "AspNetUserRoles",
                column: "RoleId");

            migrationBuilder.CreateIndex(
                name: "EmailIndex",
                table: "AspNetUsers",
                column: "NormalizedEmail");

            migrationBuilder.CreateIndex(
                name: "UserNameIndex",
                table: "AspNetUsers",
                column: "NormalizedUserName",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Bookings_TroId",
                table: "Bookings",
                column: "TroId");

            migrationBuilder.CreateIndex(
                name: "IX_Bookings_UserId",
                table: "Bookings",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_ChatMessages_KhachThueId",
                table: "ChatMessages",
                column: "KhachThueId");

            migrationBuilder.CreateIndex(
                name: "IX_ChatMessages_TroId",
                table: "ChatMessages",
                column: "TroId");

            migrationBuilder.CreateIndex(
                name: "IX_ChatMessages_UserId_NgayGui",
                table: "ChatMessages",
                columns: new[] { "UserId", "NgayGui" });

            migrationBuilder.CreateIndex(
                name: "IX_ChiSoDienNuocs_TroId_Thang_Nam",
                table: "ChiSoDienNuocs",
                columns: new[] { "TroId", "Thang", "Nam" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Favorites_TroId",
                table: "Favorites",
                column: "TroId");

            migrationBuilder.CreateIndex(
                name: "IX_HoaDons_ChiSoDienNuocId",
                table: "HoaDons",
                column: "ChiSoDienNuocId");

            migrationBuilder.CreateIndex(
                name: "IX_HoaDons_HopDongId",
                table: "HoaDons",
                column: "HopDongId");

            migrationBuilder.CreateIndex(
                name: "IX_HoaDons_TroId_Thang_Nam",
                table: "HoaDons",
                columns: new[] { "TroId", "Thang", "Nam" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_HoaDons_UserId",
                table: "HoaDons",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_HopDongs_BookingId",
                table: "HopDongs",
                column: "BookingId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_HopDongs_KhachThueId",
                table: "HopDongs",
                column: "KhachThueId");

            migrationBuilder.CreateIndex(
                name: "IX_HopDongs_TroId",
                table: "HopDongs",
                column: "TroId");

            migrationBuilder.CreateIndex(
                name: "IX_HopDongs_UserId",
                table: "HopDongs",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_KhachThues_SoCCCD",
                table: "KhachThues",
                column: "SoCCCD",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_KhachThues_TroId",
                table: "KhachThues",
                column: "TroId");

            migrationBuilder.CreateIndex(
                name: "IX_KhachThues_UserId",
                table: "KhachThues",
                column: "UserId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_LichSuThanhToans_HoaDonId",
                table: "LichSuThanhToans",
                column: "HoaDonId");

            migrationBuilder.CreateIndex(
                name: "IX_LichSuThanhToans_NguoiXacNhanId",
                table: "LichSuThanhToans",
                column: "NguoiXacNhanId");

            migrationBuilder.CreateIndex(
                name: "IX_LichSuThanhToans_YeuCauSuaChuaId",
                table: "LichSuThanhToans",
                column: "YeuCauSuaChuaId");

            migrationBuilder.CreateIndex(
                name: "IX_Reviews_TroId",
                table: "Reviews",
                column: "TroId");

            migrationBuilder.CreateIndex(
                name: "IX_Reviews_UserId",
                table: "Reviews",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_TroDichVus_DichVuId",
                table: "TroDichVus",
                column: "DichVuId");

            migrationBuilder.CreateIndex(
                name: "IX_TroDichVus_TroId_DichVuId",
                table: "TroDichVus",
                columns: new[] { "TroId", "DichVuId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Tros_CategoryId",
                table: "Tros",
                column: "CategoryId");

            migrationBuilder.CreateIndex(
                name: "IX_Tros_UserId",
                table: "Tros",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_YeuCauLienHes_TroId",
                table: "YeuCauLienHes",
                column: "TroId");

            migrationBuilder.CreateIndex(
                name: "IX_YeuCauLienHes_UserId",
                table: "YeuCauLienHes",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_YeuCauSuaChuas_KhachThueId",
                table: "YeuCauSuaChuas",
                column: "KhachThueId");

            migrationBuilder.CreateIndex(
                name: "IX_YeuCauSuaChuas_TroId",
                table: "YeuCauSuaChuas",
                column: "TroId");

            migrationBuilder.CreateIndex(
                name: "IX_YeuCauSuaChuas_UserId",
                table: "YeuCauSuaChuas",
                column: "UserId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AnhPhongs");

            migrationBuilder.DropTable(
                name: "AspNetRoleClaims");

            migrationBuilder.DropTable(
                name: "AspNetUserClaims");

            migrationBuilder.DropTable(
                name: "AspNetUserLogins");

            migrationBuilder.DropTable(
                name: "AspNetUserRoles");

            migrationBuilder.DropTable(
                name: "AspNetUserTokens");

            migrationBuilder.DropTable(
                name: "CaiDatThanhToans");

            migrationBuilder.DropTable(
                name: "ChatMessages");

            migrationBuilder.DropTable(
                name: "Favorites");

            migrationBuilder.DropTable(
                name: "LichSuHoatDongs");

            migrationBuilder.DropTable(
                name: "LichSuThanhToans");

            migrationBuilder.DropTable(
                name: "Notifications");

            migrationBuilder.DropTable(
                name: "Reviews");

            migrationBuilder.DropTable(
                name: "ThongTinNhaTros");

            migrationBuilder.DropTable(
                name: "TroDichVus");

            migrationBuilder.DropTable(
                name: "YeuCauLienHes");

            migrationBuilder.DropTable(
                name: "AspNetRoles");

            migrationBuilder.DropTable(
                name: "HoaDons");

            migrationBuilder.DropTable(
                name: "YeuCauSuaChuas");

            migrationBuilder.DropTable(
                name: "DichVus");

            migrationBuilder.DropTable(
                name: "ChiSoDienNuocs");

            migrationBuilder.DropTable(
                name: "HopDongs");

            migrationBuilder.DropTable(
                name: "Bookings");

            migrationBuilder.DropTable(
                name: "KhachThues");

            migrationBuilder.DropTable(
                name: "Tros");

            migrationBuilder.DropTable(
                name: "AspNetUsers");

            migrationBuilder.DropTable(
                name: "Categories");
        }
    }
}
