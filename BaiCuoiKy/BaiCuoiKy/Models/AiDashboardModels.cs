namespace BaiCuoiKy.Models.Ai;

/// <summary>AI #1: security events, anomaly alerts and batch processing status.</summary>
public sealed class SecurityDashboardModel
{
    public int PendingEvents { get; set; }
    public int UnreviewedAlerts { get; set; }
    public string ModelStatus { get; set; } = "Chưa huấn luyện";
    public string? Notice { get; set; }
    public List<SecurityAlertRow> Alerts { get; set; } = [];
}

public sealed class SecurityAlertRow
{
    public long Id { get; set; }
    public long? EventId { get; set; }
    public string? UserId { get; set; }
    public string Kind { get; set; } = "";
    public decimal RiskScore { get; set; }
    public string Severity { get; set; } = "";
    public string Status { get; set; } = "";
    public string Explanation { get; set; } = "";
    public string? ActionAdvice { get; set; }
    public DateTime DetectedAt { get; set; }
}

/// <summary>AI #5: monthly revenue, occupancy and rental demand forecasts.</summary>
public sealed class ForecastDashboardModel
{
    public int HistoricalMonths { get; set; }
    public int CompletedMonths { get; set; }
    public string ModelStatus { get; set; } = "AI Dự Báo";
    public string ValidationSummary { get; set; } = "Chưa có kết quả kiểm định lịch sử";
    public string? Notice { get; set; }
    public List<ForecastRow> Forecasts { get; set; } = [];
}

public sealed class ForecastRow
{
    public string ModelVersion { get; set; } = "";
    public List<string> InputMonths { get; set; } = [];
    public string Target { get; set; } = "";
    public DateOnly PeriodStart { get; set; }
    public DateOnly PeriodEnd { get; set; }
    public decimal PredictedValue { get; set; }
    public decimal? LowerBound { get; set; }
    public decimal? UpperBound { get; set; }
    public DateTime GeneratedAt { get; set; }
    public decimal? CurrentMonthRevenuePaidToDate { get; set; }
    public decimal? CurrentMonthRevenueEstimate { get; set; }
    public decimal RiskScore { get; set; }
    public string SeverityLevel { get; set; } = "INFO";
    public string Reason { get; set; } = "";
    public decimal? SuggestedRent { get; set; }
}

/// <summary>AI #4: candidate business anomalies are shown for Admin review.</summary>
public sealed class BusinessAnomalyDashboardModel
{
    public int ScannedRows { get; set; }
    public int PendingReviews { get; set; }
    public string ModelStatus { get; set; } = "AI Nghiệp Vụ";
    public string? Notice { get; set; }
    public List<BusinessAnomalyRow> Anomalies { get; set; } = [];
}

public sealed class BusinessAnomalyRow
{
    public long Id { get; set; }
    public string SourceTable { get; set; } = "";
    public string SourceId { get; set; } = "";
    public string Type { get; set; } = "";
    public decimal Score { get; set; }
    public string Status { get; set; } = "";
    public string Explanation { get; set; } = "";
    public DateTime DetectedAt { get; set; }
}
