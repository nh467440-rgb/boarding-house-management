using System.ComponentModel.DataAnnotations;

namespace BaiCuoiKy.Models
{
    public class Tro
    {
        public int Id { get; set; }

        [Required(ErrorMessage = "Tên phòng không được để trống")]
        public string TieuDe { get; set; } = string.Empty;

        public string MaPhong { get; set; } = string.Empty;

        public string MoTa { get; set; } = string.Empty;

        public decimal Gia { get; set; }

        public decimal TienCoc { get; set; }

        public double DienTich { get; set; }

        public DateTime NgayDang { get; set; } = DateTime.Now;

        public TrangThaiPhong TrangThai { get; set; } = TrangThaiPhong.DangTrong;

        public bool IsDeleted { get; set; } = false;

        public int ViewCount { get; set; } = 0;

        public string UserId { get; set; } = string.Empty;

        public ApplicationUser? User { get; set; }

        public int? CategoryId { get; set; }

        public Category? Category { get; set; }

        public ICollection<AnhPhong> AnhPhongs { get; set; } = new List<AnhPhong>();

        public ICollection<Review> Reviews { get; set; } = new List<Review>();

        public ICollection<Booking> Bookings { get; set; } = new List<Booking>();

        public ICollection<Favorite> Favorites { get; set; } = new List<Favorite>();

        public ICollection<TroDichVu> TroDichVus { get; set; } = new List<TroDichVu>();
    }
}