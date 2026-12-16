using System.Text.Json;
using BaiCuoiKy.Models.Ai;
using BaiCuoiKy.Services;
using BaiCuoiKy.Services.Ai;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Npgsql;

namespace BaiCuoiKy.Controllers;

/// <summary>AI #5: learns monthly revenue, occupancy and rental-demand forecasts in ASP.NET.</summary>
[Authorize(Roles = "Admin")]
public sealed class ForecastController : Controller
{
    private const string ModelName = "house88-monthly-forecast-mlp-aspnet";
    private const string ModelVersion = "forecast-hybrid-mlp-csharp-v3";
    private const string ArtifactFile = "monthly-forecast-v3.json";
    private const string SeasonalFallbackVersion = "forecast-seasonal-fallback-v1";
    private const int SequenceMonths = 12;
    private const int MinimumTrainingMonths = 24;
    private const int MinimumForecastMonths = 6;
    private const int HorizonMonths = 3;
    private readonly IConfiguration _configuration;
    private readonly NativeAiModelStore _models;
    private readonly ILogger<ForecastController> _logger;
    private static readonly SemaphoreSlim AutoForecastGate = new(1, 1);
    private static readonly string[] Targets = ["REVENUE", "OCCUPANCY", "RENTAL_DEMAND"];

    public ForecastController(IConfiguration configuration, NativeAiModelStore models, ILogger<ForecastController> logger)
    {
        _configuration = configuration; _models = models; _logger = logger;
    }

    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var model = new ForecastDashboardModel();
        try
        {
            var generated = await EnsureForecastsAsync(cancellationToken);
            if (generated.HasValue)
                model.Notice = $"AI đã bổ sung/cập nhật {generated.Value:N0} chỉ số dự báo.";
        }
        catch (Exception exception) when (IsDatabaseError(exception) || exception is IOException or InvalidDataException or JsonException or InvalidOperationException)
        {
            _logger.LogWarning(exception, "Automatic AI #5 forecast update failed.");
            model.Notice = exception is InvalidOperationException ? exception.Message :
                "Chưa thể tự động dự báo; kiểm tra PostgreSQL và lịch sử dữ liệu.";
        }
        try
        {
            var artifact = await _models.LoadAsync(ArtifactFile, cancellationToken);
            if (artifact is not null)
                model.ValidationSummary = $"Doanh thu {Metric(artifact, "wape_revenue"):P1}; lấp đầy {Metric(artifact, "wape_occupancy"):P1}; nhu cầu {Metric(artifact, "wape_demand"):P1}";
            var historicalSeries = await LoadMonthlySeriesAsync(cancellationToken, includeCurrentMonthEstimate: true);
            model.HistoricalMonths = historicalSeries.Months.Count;
            model.CompletedMonths = historicalSeries.CompletedMonthCount;
            await using var connection = await OpenAsync(cancellationToken);
            await using var command = new NpgsqlCommand("""
                SELECT "TargetName", "PeriodStart", "PeriodEnd", "PredictedValue", "LowerBound", "UpperBound",
                       "GeneratedAt", "ModelVersion", "RiskScore", "SeverityLevel", "Reason", "SuggestedRent",
                       "InputSummary"::text
                FROM ai."ForecastResults"
                WHERE "ModelName" = @name AND "ModelVersion" IN (@version, @fallbackVersion)
                ORDER BY "PeriodStart" DESC,
                         CASE "TargetName" WHEN 'REVENUE' THEN 1 WHEN 'OCCUPANCY' THEN 2 ELSE 3 END
                LIMIT 36;
                """, connection);
            command.Parameters.AddWithValue("name", ModelName);
            command.Parameters.AddWithValue("version", ModelVersion);
            command.Parameters.AddWithValue("fallbackVersion", SeasonalFallbackVersion);
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                var inputSummary = reader.GetString(12);
                model.Forecasts.Add(new ForecastRow
                {
                    Target = reader.GetString(0), PeriodStart = DateOnly.FromDateTime(reader.GetDateTime(1)),
                    PeriodEnd = DateOnly.FromDateTime(reader.GetDateTime(2)), PredictedValue = reader.GetDecimal(3),
                    LowerBound = reader.IsDBNull(4) ? null : reader.GetDecimal(4),
                    UpperBound = reader.IsDBNull(5) ? null : reader.GetDecimal(5), GeneratedAt = reader.GetDateTime(6),
                    ModelVersion = reader.GetString(7),
                    RiskScore = reader.GetDecimal(8),
                    SeverityLevel = reader.GetString(9),
                    Reason = reader.GetString(10),
                    SuggestedRent = reader.IsDBNull(11) ? null : reader.GetDecimal(11),
                    InputMonths = ReadInputMonths(inputSummary),
                    CurrentMonthRevenuePaidToDate = ReadInputSummaryDecimal(inputSummary, "current_month_revenue_paid_to_date"),
                    CurrentMonthRevenueEstimate = ReadInputSummaryDecimal(inputSummary, "current_month_revenue_estimate")
                });
            }
            if (model.Forecasts.Any(row => row.ModelVersion == SeasonalFallbackVersion))
            {
                model.ValidationSummary = $"Chưa có kiểm định học sâu; cần tối thiểu {MinimumTrainingMonths} tháng lịch sử";
            }
        }
        catch (Exception exception) when (IsDatabaseError(exception) || exception is IOException or InvalidDataException or JsonException)
        {
            _logger.LogError(exception, "Could not load AI #5 forecast screen.");
            model.Notice = "Không đọc được dữ liệu dự báo. Chi tiết: " + exception.Message;
        }
        return View(model);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Generate(CancellationToken cancellationToken)
    {
        if (!await AutoForecastGate.WaitAsync(0, cancellationToken))
        {
            TempData["AiNotice"] = "Một chu kỳ dự báo đang chạy; kết quả sẽ được cập nhật sau khi hoàn tất.";
            return RedirectToAction(nameof(Index));
        }

        try
        {
            var written = await RunForecastAsync(cancellationToken);
            TempData["AiNotice"] = $"Mô hình đã tạo/cập nhật {written} giá trị dự báo cho 3 tháng tiếp theo.";
        }
        catch (Exception exception) when (IsDatabaseError(exception) || exception is IOException or InvalidDataException or JsonException or InvalidOperationException)
        {
            _logger.LogError(exception, "AI #5 forecast run failed.");
            TempData["AiError"] = exception is InvalidOperationException ? exception.Message :
                "Không thể huấn luyện hoặc lưu dự báo. Kiểm tra dữ liệu và các bảng ai trong AI.sql.";
        }
        finally
        {
            AutoForecastGate.Release();
        }
        return RedirectToAction(nameof(Index));
    }

    private async Task<int> RunForecastAsync(CancellationToken cancellationToken)
    {
        var series = await LoadMonthlySeriesAsync(cancellationToken, includeCurrentMonthEstimate: true);
        if (series.Months.Count == 0)
            throw new InvalidOperationException("Chưa có dữ liệu lịch sử để dự báo; hãy tạo phòng, hợp đồng và hóa đơn.");
        var artifact = await _models.LoadAsync(ArtifactFile, cancellationToken);
        if (series.CompletedMonthCount >= MinimumTrainingMonths &&
            (artifact is null || artifact.ModelVersion != ModelVersion || artifact.TrainedAtUtc < DateTime.UtcNow.AddDays(-7)))
            artifact = await TrainAsync(cancellationToken);
        else if (artifact?.ModelVersion != ModelVersion)
            artifact = null;
        var written = await SaveForecastsAsync(artifact, series, cancellationToken);
        await EvaluateCompletedAsync(series, cancellationToken);
        return written;
    }

    internal async Task<int> RunScheduledForecastAsync(CancellationToken cancellationToken)
    {
        if (!await AutoForecastGate.WaitAsync(0, cancellationToken))
            return 0;

        try
        {
            return await RunForecastAsync(cancellationToken);
        }
        finally
        {
            AutoForecastGate.Release();
        }
    }

    /// <summary>Refreshes at most daily when an Admin visits the page; the hosted worker also schedules this pipeline.</summary>
    private async Task<int?> EnsureForecastsAsync(CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        var firstFutureMonth = new DateOnly(DateTime.Today.Year, DateTime.Today.Month, 1).AddMonths(1);
        var lastFutureMonth = firstFutureMonth.AddMonths(HorizonMonths - 1);
        async Task<DateTime?> LatestAsync()
        {
            await using var connection = await OpenAsync(cancellationToken);
            await using var command = new NpgsqlCommand("""
                SELECT MAX("GeneratedAt") FROM ai."ForecastResults"
                WHERE "ModelName" = @name AND "ModelVersion" IN (@version, @fallbackVersion)
                  AND "PeriodStart" BETWEEN @first AND @last;
                """, connection);
            command.Parameters.AddWithValue("name", ModelName);
            command.Parameters.AddWithValue("version", ModelVersion);
            command.Parameters.AddWithValue("fallbackVersion", SeasonalFallbackVersion);
            command.Parameters.AddWithValue("first", firstFutureMonth);
            command.Parameters.AddWithValue("last", lastFutureMonth);
            var result = await command.ExecuteScalarAsync(cancellationToken);
            return result is DateTime timestamp ? timestamp : null;
        }

        var latest = await LatestAsync();
        if (latest.HasValue && latest.Value > now.AddHours(-24)) return null;
        if (!await AutoForecastGate.WaitAsync(0, cancellationToken)) return null;
        try
        {
            latest = await LatestAsync();
            if (latest.HasValue && latest.Value > DateTime.UtcNow.AddHours(-24)) return null;
            return await RunForecastAsync(cancellationToken);
        }
        finally { AutoForecastGate.Release(); }
    }

    private async Task<NativeAiArtifact> TrainAsync(CancellationToken cancellationToken)
    {
        var series = await LoadMonthlySeriesAsync(cancellationToken);
        if (series.Months.Count < MinimumTrainingMonths)
            throw new InvalidOperationException($"Cần ít nhất {MinimumTrainingMonths} tháng dữ liệu để kiểm định mạng nơ-ron; hiện có {series.Months.Count}. Có từ 6 tháng thì hệ thống vẫn xuất dự báo mùa vụ.");
        var validationMonthCount = Math.Clamp(series.Months.Count / 5, 6, 12);
        var validationStart = Math.Max(SequenceMonths + HorizonMonths, series.Months.Count - validationMonthCount);
        var trainingHistory = series.Values.Take(validationStart).ToArray();
        var center = ColumnQuantile(trainingHistory, 0.5);
        var scale = InterquartileScale(trainingHistory);
        var normalized = series.Values.Select(row => Normalize(row, center, scale)).ToArray();
        var inputs = new List<double[]>();
        var outputs = new List<double[]>();
        var targetStarts = new List<int>();
        for (var targetStart = SequenceMonths; targetStart <= normalized.Length - HorizonMonths; targetStart++)
        {
            var input = normalized.Skip(targetStart - SequenceMonths).Take(SequenceMonths).SelectMany(row => row).ToArray();
            var target = normalized.Skip(targetStart).Take(HorizonMonths).SelectMany(row => row.Take(3)).ToArray();
            inputs.Add(input); outputs.Add(target); targetStarts.Add(targetStart);
        }
        var trainIndexes = Enumerable.Range(0, targetStarts.Count)
            .Where(index => targetStarts[index] + HorizonMonths <= validationStart).ToArray();
        var validationIndexes = Enumerable.Range(0, targetStarts.Count)
            .Where(index => targetStarts[index] >= validationStart).ToArray();
        if (trainIndexes.Length < 4 || validationIndexes.Length == 0)
            throw new InvalidOperationException("Không đủ cửa sổ chuỗi thời gian để huấn luyện; hãy thêm dữ liệu lịch sử.");

        var network = NativeDenseNetwork.Create([SequenceMonths * 5, 12, 6, HorizonMonths * 3], 44);
        var trainingLoss = network.Train(trainIndexes.Select(index => inputs[index]).ToArray(),
            trainIndexes.Select(index => outputs[index]).ToArray(),
            epochs: 240, learningRate: 0.0004, maxRows: 10000, cancellationToken);

        var validation = new List<(int Start, double[] Model, double[] Seasonal, double[] Actual)>();
        for (var index = 0; index < validationIndexes.Length; index++)
        {
            var rowIndex = validationIndexes[index];
            var start = targetStarts[rowIndex];
            var normalizedPrediction = network.Predict(inputs[rowIndex]);
            var modelValues = new double[HorizonMonths * Targets.Length];
            var seasonalValues = new double[HorizonMonths * Targets.Length];
            var actualValues = new double[HorizonMonths * Targets.Length];
            for (var step = 0; step < HorizonMonths; step++)
            for (var target = 0; target < Targets.Length; target++)
            {
                var column = step * Targets.Length + target;
                modelValues[column] = Math.Max(0, normalizedPrediction[column] * scale[target] + center[target]);
                seasonalValues[column] = SeasonalBaseline(series, start + step, start, target);
                actualValues[column] = series.Values[start + step][target];
            }
            validation.Add((start, modelValues, seasonalValues, actualValues));
        }

        var modelWeights = new double[Targets.Length];
        var wapes = new double[Targets.Length, 2];
        var blendedWapes = new double[Targets.Length];
        for (var target = 0; target < Targets.Length; target++)
        {
            var modelError = 0d; var seasonalError = 0d; var actualMagnitude = 0d;
            foreach (var row in validation)
            for (var step = 0; step < HorizonMonths; step++)
            {
                var column = step * Targets.Length + target;
                modelError += Math.Abs(row.Model[column] - row.Actual[column]);
                seasonalError += Math.Abs(row.Seasonal[column] - row.Actual[column]);
                actualMagnitude += Math.Abs(row.Actual[column]);
            }
            var denominator = Math.Max(actualMagnitude, 1);
            wapes[target, 0] = modelError / denominator;
            wapes[target, 1] = seasonalError / denominator;
            // Weight the neural model more only when it won on months withheld from training.
            var relativeAdvantage = (seasonalError - modelError) / Math.Max(seasonalError + modelError, 1);
            modelWeights[target] = validation.Count < 4 ? 0.35 : Math.Clamp(0.5 + 0.4 * relativeAdvantage, 0.15, 0.85);
            var blendedError = 0d;
            foreach (var row in validation)
            for (var step = 0; step < HorizonMonths; step++)
            {
                var column = step * Targets.Length + target;
                var blended = row.Model[column] * modelWeights[target] + row.Seasonal[column] * (1 - modelWeights[target]);
                blendedError += Math.Abs(blended - row.Actual[column]);
            }
            blendedWapes[target] = blendedError / denominator;
        }

        var residualsByHorizon = Enumerable.Range(0, HorizonMonths * Targets.Length).Select(_ => new List<double>()).ToArray();
        var validationSquaredErrors = new List<double>();
        foreach (var row in validation)
        for (var step = 0; step < HorizonMonths; step++)
        for (var target = 0; target < Targets.Length; target++)
        {
            var column = step * Targets.Length + target;
            var blended = row.Model[column] * modelWeights[target] + row.Seasonal[column] * (1 - modelWeights[target]);
            var error = blended - row.Actual[column];
            residualsByHorizon[column].Add(Math.Abs(error));
            var normalizedError = error / Math.Max(scale[target], 1e-8);
            validationSquaredErrors.Add(normalizedError * normalizedError);
        }
        var validationLoss = validationSquaredErrors.Average();
        var residual90 = residualsByHorizon.Select(errors =>
            Math.Max(errors.Count == 0 ? 1 : Quantile(errors.Order().ToArray(), 0.90), 1)).ToArray();

        // Once the untouched chronological holdout has measured model-vs-seasonal error,
        // refit the network on all historical windows for the final production forecast.
        var finalNetwork = NativeDenseNetwork.Create([SequenceMonths * 5, 12, 6, HorizonMonths * 3], 44);
        trainingLoss = finalNetwork.Train(inputs.ToArray(), outputs.ToArray(),
            epochs: 240, learningRate: 0.0004, maxRows: 10000, cancellationToken);
        var artifact = new NativeAiArtifact
        {
            ModelName = ModelName, ModelVersion = ModelVersion, TrainedAtUtc = DateTime.UtcNow,
            TrainingRows = inputs.Count, ValidationLoss = validationLoss, Center = center, Scale = scale,
            Residual90 = residual90, ForecastModelWeights = modelWeights, Network = finalNetwork,
            Metrics = new Dictionary<string, object?>
            {
                ["training_mse"] = trainingLoss, ["validation_mse"] = validationLoss, ["sequence_months"] = SequenceMonths,
                ["forecast_horizon_months"] = HorizonMonths, ["historical_months"] = series.Months.Count,
                ["wape_revenue"] = blendedWapes[0], ["wape_occupancy"] = blendedWapes[1], ["wape_demand"] = blendedWapes[2],
                ["neural_weight_revenue"] = modelWeights[0], ["neural_weight_occupancy"] = modelWeights[1],
                ["neural_weight_demand"] = modelWeights[2], ["validation_windows"] = validation.Count
            }
        };
        await _models.SaveAsync(ArtifactFile, artifact, cancellationToken);
        await RegisterModelAsync(artifact, cancellationToken);
        return artifact;
    }

    private async Task<int> SaveForecastsAsync(NativeAiArtifact? artifact, MonthlySeries series, CancellationToken cancellationToken)
    {
        var useNeuralModel = artifact is not null && series.Values.Count >= SequenceMonths;
        var predictedNormalized = useNeuralModel
            ? artifact!.Network.Predict(series.Values.TakeLast(SequenceMonths)
                .Select(row => Normalize(row, artifact.Center, artifact.Scale)).SelectMany(row => row).ToArray())
            : [];
        var outputVersion = useNeuralModel ? ModelVersion : SeasonalFallbackVersion;
        var nextMonth = new DateOnly(DateTime.Today.Year, DateTime.Today.Month, 1).AddMonths(1);
        await using var connection = await OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        await using var rentCommand = new NpgsqlCommand("""
            SELECT COALESCE(AVG(NULLIF("Gia", 0)), 0)
            FROM public."Tros"
            WHERE "IsDeleted" = FALSE;
            """, connection, transaction);
        var averageRent = Convert.ToDouble(await rentCommand.ExecuteScalarAsync(cancellationToken));
        var written = 0;
        for (var step = 0; step < HorizonMonths; step++)
        {
            var period = nextMonth.AddMonths(step);
            var end = period.AddMonths(1).AddDays(-1);
            var predictions = new double[Targets.Length];
            var margins = new double[Targets.Length];
            for (var targetIndex = 0; targetIndex < Targets.Length; targetIndex++)
            {
                var seasonal = SeasonalBaseline(series, series.Months.Count + step, series.Months.Count, targetIndex);
                var neural = useNeuralModel
                    ? Math.Max(0, predictedNormalized[step * Targets.Length + targetIndex] * artifact!.Scale[targetIndex] + artifact.Center[targetIndex])
                    : seasonal;
                var neuralWeight = useNeuralModel && artifact!.ForecastModelWeights.Length > targetIndex
                    ? Math.Clamp(artifact.ForecastModelWeights[targetIndex], 0, 1) : 0.5;
                var raw = useNeuralModel
                    ? Math.Max(0, neural * neuralWeight + seasonal * (1 - neuralWeight))
                    : seasonal;
                if (targetIndex == 1) raw = Math.Clamp(raw, 0, 100);
                predictions[targetIndex] = raw;
                var margin = useNeuralModel && artifact!.Residual90.Length > step * 3 + targetIndex
                    ? artifact.Residual90[step * 3 + targetIndex]
                    : FallbackMargin(series, targetIndex);
                margins[targetIndex] = margin;
            }

            var occupancy = predictions[1];
            var riskScore = ForecastRiskScore(occupancy);
            var severity = ForecastSeverity(riskScore);
            var reason = ForecastReason(occupancy);
            var suggestedRent = averageRent > 0
                ? (decimal)(averageRent * SuggestedRentFactor(occupancy))
                : (decimal?)null;

            for (var targetIndex = 0; targetIndex < Targets.Length; targetIndex++)
            {
                var raw = predictions[targetIndex];
                var margin = margins[targetIndex];
                var lower = Math.Max(0, raw - margin);
                var upper = targetIndex == 1 ? Math.Min(100, raw + margin) : raw + margin;
                var summary = JsonSerializer.Serialize(new
                {
                    input_months = series.Months.TakeLast(SequenceMonths).Select(month => month.ToString("yyyy-MM-dd")),
                    sequence_months = SequenceMonths, horizon_step = step + 1,
                    revenue_definition = "paid HoaDons.TongTien", occupancy_definition = "active contracts / non-deleted rooms",
                    demand_definition = "non-rejected/non-cancelled Bookings counted by NgayDat",
                    current_month_revenue_paid_to_date = series.CurrentMonthRevenuePaidToDate,
                    current_month_revenue_estimate = series.CurrentMonthRevenueEstimate,
                    network_type = useNeuralModel ? "ASP.NET dense neural network blended with seasonal baseline" : "seasonal baseline fallback",
                    training_months = series.Months.Count,
                    predicted_occupancy_percent = occupancy,
                    risk_score = riskScore,
                    severity_level = severity,
                    reason,
                    pricing_method = "heuristic based on predicted occupancy; not a causal price-elasticity estimate",
                    average_current_rent = averageRent,
                    suggested_monthly_rent = suggestedRent
                });
                await using var command = new NpgsqlCommand("""
                    INSERT INTO ai."ForecastResults" AS current_forecast
                        ("ModelName", "ModelVersion", "TargetName", "PeriodStart", "PeriodEnd",
                         "PredictedValue", "LowerBound", "UpperBound", "InputSummary",
                         "RiskScore", "SeverityLevel", "Reason", "SuggestedRent")
                    VALUES (@name, @version, @target, @start, @end, @value, @lower, @upper, CAST(@summary AS jsonb),
                            @riskScore, @severity, @reason, @suggestedRent)
                    ON CONFLICT ("ModelName", "ModelVersion", "TargetName", "PeriodStart")
                    DO UPDATE SET "PeriodEnd" = EXCLUDED."PeriodEnd", "PredictedValue" = EXCLUDED."PredictedValue",
                                  "LowerBound" = EXCLUDED."LowerBound", "UpperBound" = EXCLUDED."UpperBound",
                                  "InputSummary" = EXCLUDED."InputSummary", "RiskScore" = EXCLUDED."RiskScore",
                                  "SeverityLevel" = EXCLUDED."SeverityLevel", "Reason" = EXCLUDED."Reason",
                                  "SuggestedRent" = EXCLUDED."SuggestedRent", "GeneratedAt" = NOW()
                    WHERE NOT EXISTS (SELECT 1 FROM ai."ForecastEvaluations" e
                                      WHERE e."ForecastResultId" = current_forecast."Id");
                    """, connection, transaction);
                command.Parameters.AddWithValue("name", ModelName); command.Parameters.AddWithValue("version", outputVersion);
                command.Parameters.AddWithValue("target", Targets[targetIndex]); command.Parameters.AddWithValue("start", period);
                command.Parameters.AddWithValue("end", end); command.Parameters.AddWithValue("value", (decimal)raw);
                command.Parameters.AddWithValue("lower", (decimal)lower); command.Parameters.AddWithValue("upper", (decimal)upper);
                command.Parameters.AddWithValue("summary", summary);
                command.Parameters.AddWithValue("riskScore", (decimal)riskScore);
                command.Parameters.AddWithValue("severity", severity);
                command.Parameters.AddWithValue("reason", reason);
                command.Parameters.AddWithValue("suggestedRent", (object?)suggestedRent ?? DBNull.Value);
                written += await command.ExecuteNonQueryAsync(cancellationToken);
            }
        }
        await transaction.CommitAsync(cancellationToken);
        return written;
    }

    private static double ForecastRiskScore(double occupancyPercent) =>
        Math.Clamp((70d - occupancyPercent) / 70d, 0d, 1d);

    private static string ForecastSeverity(double riskScore) => riskScore switch
    {
        >= 0.85 => "CRITICAL",
        >= 0.65 => "HIGH",
        >= 0.40 => "MEDIUM",
        _ => "LOW"
    };

    private static string ForecastReason(double occupancyPercent) => occupancyPercent switch
    {
        < 30 => $"Tỷ lệ lấp đầy dự báo chỉ {occupancyPercent:N1}%; phòng trống và nguy cơ thất thu rất cao.",
        < 50 => $"Tỷ lệ lấp đầy dự báo {occupancyPercent:N1}%; số phòng trống có thể tạo áp lực giảm doanh thu.",
        < 70 => $"Tỷ lệ lấp đầy dự báo {occupancyPercent:N1}%; cần theo dõi nhu cầu và kế hoạch cho thuê.",
        _ => $"Tỷ lệ lấp đầy dự báo {occupancyPercent:N1}%; chưa có tín hiệu rủi ro thất thu cao theo ngưỡng tham khảo."
    };

    private static double SuggestedRentFactor(double occupancyPercent) => occupancyPercent switch
    {
        < 50 => 0.90,
        < 70 => 0.95,
        >= 90 => 1.05,
        _ => 1.00
    };

    private static List<string> ReadInputMonths(string inputSummary)
    {
        using var document = JsonDocument.Parse(inputSummary);
        if (!document.RootElement.TryGetProperty("input_months", out var months) ||
            months.ValueKind != JsonValueKind.Array)
            return [];

        return months.EnumerateArray()
            .Select(month => DateOnly.Parse(month.GetString()!))
            .Select(month => month.ToString("yyyy-MM"))
            .ToList();
    }

    private static decimal? ReadInputSummaryDecimal(string inputSummary, string propertyName)
    {
        using var document = JsonDocument.Parse(inputSummary);
        return document.RootElement.TryGetProperty(propertyName, out var value) &&
               value.ValueKind == JsonValueKind.Number &&
               value.TryGetDecimal(out var result)
            ? result
            : null;
    }

    private async Task EvaluateCompletedAsync(MonthlySeries series, CancellationToken cancellationToken)
    {
        var actual = series.Months.Select((month, index) => (month, values: series.Values[index].Take(3).ToArray()))
            .ToDictionary(item => item.month, item => item.values);
        await using var connection = await OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        await using var command = new NpgsqlCommand("""
            SELECT f."Id", f."TargetName", f."PeriodStart"
            FROM ai."ForecastResults" f LEFT JOIN ai."ForecastEvaluations" e ON e."ForecastResultId" = f."Id"
            WHERE e."Id" IS NULL AND f."PeriodEnd" < CURRENT_DATE;
            """, connection, transaction);
        var rows = new List<(long Id, string Target, DateOnly Month)>();
        await using (var reader = await command.ExecuteReaderAsync(cancellationToken))
            while (await reader.ReadAsync(cancellationToken)) rows.Add((reader.GetInt64(0), reader.GetString(1), DateOnly.FromDateTime(reader.GetDateTime(2))));
        foreach (var row in rows)
        {
            if (!actual.TryGetValue(row.Month, out var values)) continue;
            var targetIndex = Array.IndexOf(Targets, row.Target);
            if (targetIndex < 0) continue;
            await using var insert = new NpgsqlCommand("""
                INSERT INTO ai."ForecastEvaluations" ("ForecastResultId", "ActualValue")
                VALUES (@id, @actual) ON CONFLICT ("ForecastResultId") DO NOTHING;
                """, connection, transaction);
            insert.Parameters.AddWithValue("id", row.Id); insert.Parameters.AddWithValue("actual", (decimal)values[targetIndex]);
            await insert.ExecuteNonQueryAsync(cancellationToken);
        }
        await transaction.CommitAsync(cancellationToken);
    }

    private async Task RegisterModelAsync(NativeAiArtifact artifact, CancellationToken cancellationToken)
    {
        var uri = _models.ArtifactUri(ArtifactFile); var sha = NativeAiModelStore.Sha256(uri);
        await using var connection = await OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        await using (var deactivate = new NpgsqlCommand("UPDATE ai.\"ModelRegistry\" SET \"IsActive\" = FALSE WHERE \"ModelName\" = @name;", connection, transaction))
        { deactivate.Parameters.AddWithValue("name", ModelName); await deactivate.ExecuteNonQueryAsync(cancellationToken); }
        await using var command = new NpgsqlCommand("""
            INSERT INTO ai."ModelRegistry" ("ModelName", "ModelVersion", "TaskName", "ArtifactUri", "ArtifactSha256", "IsActive", "Metrics")
            VALUES (@name, @version, 'REVENUE_FORECAST', @uri, @sha, TRUE, CAST(@metrics AS jsonb))
            ON CONFLICT ("ModelName", "ModelVersion") DO UPDATE SET "ArtifactUri" = EXCLUDED."ArtifactUri",
                "ArtifactSha256" = EXCLUDED."ArtifactSha256", "IsActive" = TRUE, "Metrics" = EXCLUDED."Metrics";
            """, connection, transaction);
        command.Parameters.AddWithValue("name", ModelName); command.Parameters.AddWithValue("version", ModelVersion);
        command.Parameters.AddWithValue("uri", uri); command.Parameters.AddWithValue("sha", sha);
        command.Parameters.AddWithValue("metrics", JsonSerializer.Serialize(artifact.Metrics));
        await command.ExecuteNonQueryAsync(cancellationToken); await transaction.CommitAsync(cancellationToken);
    }

    private async Task<MonthlySeries> LoadMonthlySeriesAsync(
        CancellationToken cancellationToken,
        bool includeCurrentMonthEstimate = false)
    {
        var revenue = new Dictionary<DateOnly, double>(); var demand = new Dictionary<DateOnly, double>();
        var occupied = new Dictionary<DateOnly, HashSet<int>>();
        var currentMonth = new DateOnly(DateTime.Today.Year, DateTime.Today.Month, 1);
        var lastIncludedMonth = includeCurrentMonthEstimate ? currentMonth : currentMonth.AddMonths(-1);
        var currentMonthRevenuePaidToDate = 0d;
        var currentMonthRevenueEstimate = 0d;
        var firstSource = lastIncludedMonth;
        await using var connection = await OpenAsync(cancellationToken);
        await using (var command = new NpgsqlCommand("""
            SELECT make_date("Nam", "Thang", 1), COALESCE(SUM("TongTien") FILTER (WHERE "TrangThai" = 'DaThanhToan'), 0)
            FROM public."HoaDons" GROUP BY 1 ORDER BY 1;
            """, connection))
        await using (var reader = await command.ExecuteReaderAsync(cancellationToken))
            while (await reader.ReadAsync(cancellationToken))
            {
                var month = DateOnly.FromDateTime(reader.GetDateTime(0)); revenue[month] = Convert.ToDouble(reader.GetDecimal(1));
                if (month < firstSource) firstSource = month;
            }
        await using (var command = new NpgsqlCommand("""
            SELECT date_trunc('month', "NgayDat")::date, COUNT(*)
            FROM public."Bookings"
            WHERE "TrangThai" NOT IN ('DaTuChoi', 'DaHuy') AND "NgayDat" <= CURRENT_TIMESTAMP
            GROUP BY 1 ORDER BY 1;
            """, connection))
        await using (var reader = await command.ExecuteReaderAsync(cancellationToken))
            while (await reader.ReadAsync(cancellationToken))
            {
                var month = DateOnly.FromDateTime(reader.GetDateTime(0)); demand[month] = reader.GetInt64(1);
                if (month < firstSource) firstSource = month;
            }
        if (includeCurrentMonthEstimate)
        {
            var elapsedDays = DateTime.Today.Day;
            var daysInMonth = DateTime.DaysInMonth(DateTime.Today.Year, DateTime.Today.Month);
            var monthStart = new DateOnly(currentMonth.Year, currentMonth.Month, 1);
            currentMonthRevenuePaidToDate = revenue.GetValueOrDefault(monthStart);
            currentMonthRevenueEstimate = currentMonthRevenuePaidToDate * daysInMonth / elapsedDays;
            revenue[monthStart] = currentMonthRevenueEstimate;
            demand[monthStart] = demand.GetValueOrDefault(monthStart) * (double)daysInMonth / elapsedDays;
        }
        var roomCount = 0;
        await using (var command = new NpgsqlCommand("SELECT COUNT(*) FROM public.\"Tros\" WHERE \"IsDeleted\" = FALSE;", connection))
            roomCount = Convert.ToInt32(await command.ExecuteScalarAsync(cancellationToken));
        await using (var command = new NpgsqlCommand("""
            SELECT h."TroId", h."NgayBatDau"::date, h."NgayKetThuc"::date
            FROM public."HopDongs" h JOIN public."Tros" t ON t."Id" = h."TroId" AND t."IsDeleted" = FALSE
            WHERE h."NgayKetThuc" >= h."NgayBatDau";
            """, connection))
        await using (var reader = await command.ExecuteReaderAsync(cancellationToken))
            while (await reader.ReadAsync(cancellationToken))
            {
                var roomId = reader.GetInt32(0); var start = DateOnly.FromDateTime(reader.GetDateTime(1));
                var end = DateOnly.FromDateTime(reader.GetDateTime(2));
                var month = new DateOnly(start.Year, start.Month, 1);
                if (month < firstSource) firstSource = month;
                var lastDate = end < lastIncludedMonth ? end : lastIncludedMonth;
                var last = new DateOnly(lastDate.Year, lastDate.Month, 1);
                while (month <= last)
                {
                    if (!occupied.TryGetValue(month, out var rooms)) occupied[month] = rooms = [];
                    rooms.Add(roomId); month = month.AddMonths(1);
                }
            }
        if (firstSource > lastIncludedMonth)
            return new MonthlySeries([], [], 0, currentMonthRevenuePaidToDate, currentMonthRevenueEstimate);
        var months = new List<DateOnly>(); var values = new List<double[]>();
        for (var month = firstSource; month <= lastIncludedMonth; month = month.AddMonths(1))
        {
            months.Add(month);
            var occupancy = roomCount == 0 ? 0 : Math.Clamp(occupied.GetValueOrDefault(month)?.Count ?? 0, 0, roomCount) * 100d / roomCount;
            values.Add([revenue.GetValueOrDefault(month), occupancy, demand.GetValueOrDefault(month),
                Math.Sin(2 * Math.PI * month.Month / 12), Math.Cos(2 * Math.PI * month.Month / 12)]);
        }
        var completedMonthCount = months.Count - (includeCurrentMonthEstimate && months.Count > 0 ? 1 : 0);
        return new MonthlySeries(months, values, completedMonthCount, currentMonthRevenuePaidToDate, currentMonthRevenueEstimate);
    }

    private static double SeasonalBaseline(MonthlySeries series, int forecastIndex, int observedMonths, int targetIndex)
    {
        var recentCount = Math.Min(3, observedMonths);
        var recent = series.Values.Skip(observedMonths - recentCount).Take(recentCount)
            .Select(row => row[targetIndex]).DefaultIfEmpty(0).Average();
        var sameMonthLastYear = forecastIndex - 12;
        var seasonal = sameMonthLastYear >= 0 && sameMonthLastYear < observedMonths
            ? series.Values[sameMonthLastYear][targetIndex]
            : recent;
        var value = seasonal * 0.65 + recent * 0.35;
        return targetIndex == 1 ? Math.Clamp(value, 0, 100) : Math.Max(0, value);
    }

    private static double FallbackMargin(MonthlySeries series, int targetIndex)
    {
        var changes = series.Values.Skip(1)
            .Select((row, index) => Math.Abs(row[targetIndex] - series.Values[index][targetIndex]))
            .Where(value => double.IsFinite(value)).Order().ToArray();
        if (changes.Length == 0)
        {
            var baseVal = series.Values.FirstOrDefault()?[targetIndex] ?? 0;
            return targetIndex switch
            {
                0 => Math.Max(baseVal * 0.10, 500_000),
                1 => 5.0,
                _ => Math.Max(baseVal * 0.10, 2.0)
            };
        }
        return Quantile(changes, 0.9);
    }

    private static double Metric(NativeAiArtifact artifact, string name)
    {
        if (!artifact.Metrics.TryGetValue(name, out var raw) || raw is null) return 0;
        if (raw is double value) return value;
        if (raw is JsonElement element && element.ValueKind == JsonValueKind.Number && element.TryGetDouble(out value))
            return value;
        return double.TryParse(Convert.ToString(raw, System.Globalization.CultureInfo.InvariantCulture),
            System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out value) ? value : 0;
    }

    private static volatile bool _schemaEnsured;
    private static async Task EnsureSchemaAsync(NpgsqlConnection connection, CancellationToken cancellationToken)
    {
        if (_schemaEnsured) return;
        try
        {
            await using var command = new NpgsqlCommand("""
                ALTER TABLE ai."ForecastResults" 
                    ADD COLUMN IF NOT EXISTS "RiskScore" NUMERIC(5, 4) DEFAULT 0,
                    ADD COLUMN IF NOT EXISTS "SeverityLevel" VARCHAR(32) DEFAULT 'LOW',
                    ADD COLUMN IF NOT EXISTS "Reason" TEXT DEFAULT '',
                    ADD COLUMN IF NOT EXISTS "SuggestedRent" NUMERIC(14, 2);
                """, connection);
            await command.ExecuteNonQueryAsync(cancellationToken);
            _schemaEnsured = true;
        }
        catch
        {
            // Bỏ qua nếu người dùng không đủ quyền ALTER hoặc bảng chưa được tạo
        }
    }

    private async Task<NpgsqlConnection> OpenAsync(CancellationToken cancellationToken)
    {
        var connection = new NpgsqlConnection(PostgresConnectionFactory.ResolveNpgsqlConnectionString(_configuration));
        await connection.OpenAsync(cancellationToken);
        try
        {
            await PostgresRlsContext.ApplyAsync(connection, User, cancellationToken);
            await EnsureSchemaAsync(connection, cancellationToken);
        }
        catch { await connection.DisposeAsync(); throw; }
        return connection;
    }
    private static bool IsDatabaseError(Exception exception) => exception is NpgsqlException or InvalidOperationException or ArgumentException;
    private static double[] Normalize(double[] row, double[] center, double[] scale) => row.Select((v, i) => Math.Clamp((v - center[i]) / Math.Max(scale[i], 1e-8), -8, 8)).ToArray();
    private static double[] ColumnQuantile(IReadOnlyList<double[]> rows, double q) =>
        Enumerable.Range(0, rows[0].Length).Select(column => Quantile(rows.Select(row => row[column]).Order().ToArray(), q)).ToArray();
    private static double[] InterquartileScale(IReadOnlyList<double[]> rows)
    {
        var q25 = ColumnQuantile(rows, .25); var q75 = ColumnQuantile(rows, .75);
        return q25.Select((value, index) => q75[index] - value < 1e-5 ? 1 : q75[index] - value).ToArray();
    }
    private static double Quantile(double[] sorted, double q)
    {
        if (sorted.Length == 0) return 0;
        var position = (sorted.Length - 1) * Math.Clamp(q, 0, 1); var lo = (int)Math.Floor(position); var hi = (int)Math.Ceiling(position);
        return sorted[lo] + (sorted[hi] - sorted[lo]) * (position - lo);
    }
    private sealed record MonthlySeries(
        List<DateOnly> Months,
        List<double[]> Values,
        int CompletedMonthCount,
        double CurrentMonthRevenuePaidToDate,
        double CurrentMonthRevenueEstimate);
}
