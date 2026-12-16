namespace BaiCuoiKy.Models
{
    public class TroDichVu
    {
        public int Id { get; set; }

        public int TroId { get; set; }

        public Tro? Tro { get; set; }

        public int DichVuId { get; set; }

        public DichVu? DichVu { get; set; }
    }
}