namespace BaiCuoiKy.Models
{
    public class AnhPhong
    {
        public int Id { get; set; }

        public string Url { get; set; } = string.Empty;

        public bool IsMain { get; set; } = false;

        public int TroId { get; set; }

        public Tro? Tro { get; set; }
    }
}