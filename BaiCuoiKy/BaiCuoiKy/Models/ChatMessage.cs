using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace BaiCuoiKy.Models
{
    public class ChatMessage
    {
        [Key]
        public int Id { get; set; }

        [Required]
        [StringLength(450)]
        public string UserId { get; set; } = string.Empty;

        public int? TroId { get; set; }

        public int? KhachThueId { get; set; }

        [Required]
        [StringLength(1000)]
        public string NoiDung { get; set; } = string.Empty;

        [Required]
        [StringLength(30)]
        public string NguoiGui { get; set; } = "KhachThue";

        public bool DaDoc { get; set; } = false;

        public DateTime NgayGui { get; set; } = DateTime.Now;

        [ForeignKey("UserId")]
        public ApplicationUser? User { get; set; }

        [ForeignKey("TroId")]
        public Tro? Tro { get; set; }

        [ForeignKey("KhachThueId")]
        public KhachThue? KhachThue { get; set; }
    }
}
