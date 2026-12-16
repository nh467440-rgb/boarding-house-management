using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace BaiCuoiKy.Models
{
    [Table("SecurityEvents")]
    public class SecurityEvent
    {
        [Key]
        public long Id { get; set; }

        [Required]
        [MaxLength(100)]
        public string EventType { get; set; } = string.Empty;

        [MaxLength(150)]
        public string? AccountKey { get; set; }

        [MaxLength(200)]
        public string? AccountLabel { get; set; }

        [MaxLength(100)]
        public string? IpAddress { get; set; }

        public string? Detail { get; set; }

        [MaxLength(500)]
        public string? RequestPath { get; set; }

        [MaxLength(50)]
        public string Severity { get; set; } = "Info";

        public DateTime OccurredAtUtc { get; set; } = DateTime.UtcNow;

        public int? LoginHourLocal { get; set; }

        public int? RecentFailures { get; set; }

        public bool? NewIp { get; set; }

        public int? RecentLogins { get; set; }

        public int? DistinctIps { get; set; }

        public float? AnomalyScore { get; set; }
    }
}
