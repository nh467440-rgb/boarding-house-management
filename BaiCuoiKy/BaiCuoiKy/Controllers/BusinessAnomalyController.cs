using System.Text.Json;
using System.Globalization;
using BaiCuoiKy.Models.Ai;
using BaiCuoiKy.Services;
using BaiCuoiKy.Services.Ai;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Npgsql;

namespace BaiCuoiKy.Controllers;

/// <summary>AI #4: detects suspicious invoices, meter readings, repairs and overlapping contracts.</summary>
[Authorize(Roles = "Admin")]
public sealed class BusinessAnomalyController : Controller
{
    private const string ModelName = "house88-business-anomaly-autoencoder-aspnet";
    private const string ModelVersion = "business-ae-csharp-v3";
    private const string ArtifactFile = "business-anomaly-autoencoder-v3.json";
    private const double AlertThreshold = 0.72;
    private readonly IConfiguration _configuration;
    private readonly NativeAiModelStore _models;
    private readonly ILogger<BusinessAnomalyController> _logger;
    private static readonly SemaphoreSlim AutoScanGate = new(1, 1);
    private static long _lastAutoScanUtcTicks;
    private static readonly string[] Sources = ["HoaDons", "ChiSoDienNuocs", "YeuCauSuaChuas", "HopDongs"];
    private static readonly string[] FeatureNames = [
        "type_HoaDons", "type_ChiSoDienNuocs", "type_YeuCauSuaChuas", "type_HopDongs",
        "amount", "electric_charge", "water_charge", "rent", "deposit", "area", "electric_usage",
        "water_usage", "duration_days", "amount_to_rent", "utility_error_ratio", "component_mismatch_ratio",
        "room_mismatch", "overlap_or_duplicate_count"];

    public BusinessAnomalyController(IConfiguration configuration, NativeAiModelStore models, ILogger<BusinessAnomalyController> logger)
    { _configuration = configuration; _models = models; _logger = logger; }

    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var model = new BusinessAnomalyDashboardModel();
        var previousScan = Interlocked.Read(ref _lastAutoScanUtcTicks);
        if ((DateTime.UtcNow - new DateTime(previousScan, DateTimeKind.Utc)).TotalHours >= 6 &&
            await AutoScanGate.WaitAsync(0, cancellationToken))
        {
            try
            {
                previousScan = Interlocked.Read(ref _lastAutoScanUtcTicks);
                if ((DateTime.UtcNow - new DateTime(previousScan, DateTimeKind.Utc)).TotalHours >= 6)
                {
                    var result = await RunScanAsync(forceTrain: false, cancellationToken);
                    Interlocked.Exchange(ref _lastAutoScanUtcTicks, DateTime.UtcNow.Ticks);
                    model.ScannedRows = result.Scanned;
                    model.Notice = result.Scanned == 0
                        ? "Không có bản ghi nghiệp vụ mới kể từ lần quét trước; các cảnh báo cũ được giữ nguyên."
                        : result.UsedRulesOnly
                        ? $"Đã kiểm tra {result.Scanned:N0} bản ghi mới bằng quy tắc; chưa đủ mẫu sạch để huấn luyện autoencoder. Có {result.Found:N0} cảnh báo mới."
                        : $"Đã kiểm tra {result.Scanned:N0} bản ghi mới; tạo {result.Found:N0} cảnh báo mới.";
                }
            }
            catch (Exception exception) when (IsDatabaseError(exception) || exception is IOException or InvalidDataException or JsonException or InvalidOperationException)
            {
                _logger.LogWarning(exception, "Scheduled-on-page AI #4 scan failed.");
                model.Notice = exception is InvalidOperationException ? exception.Message :
                    "Chưa thể tự động quét; kiểm tra kết nối PostgreSQL và chạy SQL2 (1).sql cùng AI.sql.";
            }
            finally { AutoScanGate.Release(); }
        }
        try
        {
            await using var connection = await OpenAsync(cancellationToken);
            await using (var count = new NpgsqlCommand("SELECT COUNT(*) FROM ai.\"BusinessAnomalies\" WHERE \"ReviewStatus\" = 'PENDING';", connection))
                model.PendingReviews = Convert.ToInt32(await count.ExecuteScalarAsync(cancellationToken));
            await using var command = new NpgsqlCommand("""
                SELECT "Id", "SourceTable", "SourceId", "AnomalyType", "AnomalyScore", "ReviewStatus",
                       "Explanation"::text, "DetectedAt"
                FROM ai."BusinessAnomalies" ORDER BY "DetectedAt" DESC, "Id" DESC LIMIT 200;
                """, connection);
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
                model.Anomalies.Add(new BusinessAnomalyRow
                {
                    Id = reader.GetInt64(0), SourceTable = reader.GetString(1), SourceId = reader.GetString(2),
                    Type = reader.GetString(3), Score = reader.GetDecimal(4), Status = reader.GetString(5),
                    Explanation = FormatExplanation(reader.GetString(6)), DetectedAt = reader.GetDateTime(7)
                });
        }
        catch (Exception exception) when (IsDatabaseError(exception) || exception is IOException or InvalidDataException or JsonException)
        {
            _logger.LogError(exception, "Could not load AI #4 business anomaly screen.");
            model.Notice = "Không đọc được bảng AI. Chi tiết: " + exception.Message;
        }
        return View(model);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Scan(bool forceTrain = false, CancellationToken cancellationToken = default)
    {
        if (!await AutoScanGate.WaitAsync(0, cancellationToken))
        {
            TempData["AiNotice"] = "Một chu kỳ quét đang chạy; kết quả sẽ được cập nhật sau khi hoàn tất.";
            return RedirectToAction(nameof(Index));
        }

        try
        {
            var result = await RunScanAsync(forceTrain, cancellationToken);
            TempData["AiNotice"] = result.Scanned == 0
                ? "Không có bản ghi nghiệp vụ mới kể từ lần quét trước; các cảnh báo cũ được giữ nguyên."
                : result.UsedRulesOnly
                ? $"Đã kiểm tra {result.Scanned:N0} bản ghi mới bằng quy tắc; chưa đủ mẫu sạch để huấn luyện autoencoder. Có {result.Found:N0} cảnh báo mới."
                : $"AI nghiệp vụ đã kiểm tra {result.Scanned:N0} bản ghi mới và tạo {result.Found:N0} cảnh báo mới.";
        }
        catch (Exception exception) when (IsDatabaseError(exception) || exception is IOException or InvalidDataException or JsonException or InvalidOperationException)
        {
            _logger.LogError(exception, "AI #4 business anomaly scan failed.");
            TempData["AiError"] = exception is InvalidOperationException ? exception.Message :
                "Không thể quét dữ liệu. Kiểm tra kết nối và tên cột PostgreSQL.";
        }
        finally
        {
            AutoScanGate.Release();
        }
        return RedirectToAction(nameof(Index));
    }

    private async Task<(int Scanned, int Found, bool UsedRulesOnly)> RunScanAsync(bool forceTrain, CancellationToken cancellationToken)
    {
        var scanState = await LoadScanStateAsync(cancellationToken);
        var records = await CollectRecordsAsync(scanState, cancellationToken);
        if (records.Count == 0)
            return (0, 0, false);

        var artifact = await _models.LoadAsync(ArtifactFile, cancellationToken);
        if (forceTrain || artifact is null || artifact.ModelVersion != ModelVersion || artifact.TrainedAtUtc < DateTime.UtcNow.AddDays(-7))
        {
            try
            {
                var trainingRecords = await CollectRecordsAsync(
                    Sources.ToDictionary(source => source, _ => 0L),
                    cancellationToken);
                artifact = await TrainAsync(trainingRecords, cancellationToken);
            }
            catch (InvalidOperationException exception) when (artifact is null || artifact.ModelVersion != ModelVersion)
            {
                _logger.LogInformation(exception, "AI #4 is using deterministic checks because there is not enough clean training data yet.");
                artifact = null;
            }
            catch (InvalidOperationException exception)
            {
                _logger.LogWarning(exception, "AI #4 keeps its existing model and continues scanning with it.");
            }
        }
        var found = 0;
        foreach (var record in records)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var error = 0d;
            var learned = 0d;
            if (artifact is not null)
            {
                var normalized = Normalize(record.Features, artifact.Center, artifact.Scale);
                error = Mse(artifact.Network.Predict(normalized), normalized);
                var threshold = Math.Max(artifact.Threshold, 1e-8);
                if (error > threshold)
                    learned = Math.Clamp(AlertThreshold + .28 * (error - threshold) / threshold, AlertThreshold, 1);
            }
            var score = Math.Max(learned, record.RuleScore);
            if (score >= AlertThreshold && await SaveAnomalyAsync(record, score, error, artifact, learned, cancellationToken)) found++;
        }
        await AdvanceScanStateAsync(records, cancellationToken);
        return (records.Count, found, artifact is null);
    }

    internal async Task<(int Scanned, int Found, bool UsedRulesOnly)> RunScheduledScanAsync(
        CancellationToken cancellationToken)
    {
        if (!await AutoScanGate.WaitAsync(0, cancellationToken))
            return (0, 0, true);

        try
        {
            var result = await RunScanAsync(forceTrain: false, cancellationToken);
            Interlocked.Exchange(ref _lastAutoScanUtcTicks, DateTime.UtcNow.Ticks);
            return result;
        }
        finally
        {
            AutoScanGate.Release();
        }
    }

    private async Task<Dictionary<string, long>> LoadScanStateAsync(CancellationToken cancellationToken)
    {
        await using var connection = await OpenAsync(cancellationToken);
        await using (var initialize = new NpgsqlCommand("""
            CREATE TABLE IF NOT EXISTS ai."BusinessAnomalyScanState" (
                "SourceTable" VARCHAR(100) PRIMARY KEY,
                "LastSourceId" BIGINT NOT NULL DEFAULT 0,
                "UpdatedAt" TIMESTAMPTZ NOT NULL DEFAULT NOW()
            );
            INSERT INTO ai."BusinessAnomalyScanState" ("SourceTable", "LastSourceId")
            SELECT source."SourceTable", source."LastSourceId"
            FROM (
                SELECT 'HoaDons' AS "SourceTable", COALESCE(MAX("Id"), 0)::bigint AS "LastSourceId" FROM public."HoaDons"
                UNION ALL
                SELECT 'ChiSoDienNuocs', COALESCE(MAX("Id"), 0)::bigint FROM public."ChiSoDienNuocs"
                UNION ALL
                SELECT 'YeuCauSuaChuas', COALESCE(MAX("Id"), 0)::bigint FROM public."YeuCauSuaChuas"
                UNION ALL
                SELECT 'HopDongs', COALESCE(MAX("Id"), 0)::bigint FROM public."HopDongs"
            ) source
            ON CONFLICT ("SourceTable") DO NOTHING;
            """, connection))
        {
            await initialize.ExecuteNonQueryAsync(cancellationToken);
        }

        var state = new Dictionary<string, long>(StringComparer.Ordinal);
        await using var command = new NpgsqlCommand("""
            SELECT "SourceTable", "LastSourceId"
            FROM ai."BusinessAnomalyScanState";
            """, connection);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
            state[reader.GetString(0)] = reader.GetInt64(1);

        foreach (var source in Sources)
        {
            if (!state.ContainsKey(source))
                throw new InvalidOperationException($"Thiếu mốc quét AI cho bảng {source}.");
        }

        return state;
    }

    private async Task AdvanceScanStateAsync(List<BusinessRecord> records, CancellationToken cancellationToken)
    {
        var latestIds = records
            .GroupBy(record => record.Source, StringComparer.Ordinal)
            .Select(group => new
            {
                Source = group.Key,
                Id = group.Max(record => long.Parse(record.SourceId, CultureInfo.InvariantCulture))
            })
            .ToArray();
        await using var connection = await OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        foreach (var item in latestIds)
        {
            await using var command = new NpgsqlCommand("""
                UPDATE ai."BusinessAnomalyScanState"
                SET "LastSourceId" = GREATEST("LastSourceId", @lastId), "UpdatedAt" = NOW()
                WHERE "SourceTable" = @source;
                """, connection, transaction);
            command.Parameters.AddWithValue("lastId", item.Id);
            command.Parameters.AddWithValue("source", item.Source);
            await command.ExecuteNonQueryAsync(cancellationToken);
        }
        await transaction.CommitAsync(cancellationToken);
    }

    private async Task<List<BusinessRecord>> CollectRecordsAsync(
        IReadOnlyDictionary<string, long> lastScannedIds,
        CancellationToken cancellationToken)
    {
        var records = new List<BusinessRecord>();
        await using var connection = await OpenAsync(cancellationToken);
        await using (var command = new NpgsqlCommand("""
            SELECT h."Id", h."TroId", h."HopDongId", h."TongTien", h."TienPhong", h."TienDien", h."TienNuoc",
                   h."TienDichVuKhac", h."NgayLap", t."Gia" AS room_rent, t."DienTich" AS area,
                   hd."TienCoc" AS deposit, hd."TroId" AS contract_room, c."DienTieuThu", c."NuocTieuThu",
                   abs(h."TongTien" - (h."TienPhong" + h."TienDien" + h."TienNuoc" + h."TienDichVuKhac")) AS component_delta,
                   COUNT(*) OVER (PARTITION BY h."TroId", h."Thang", h."Nam") AS duplicate_count
            FROM public."HoaDons" h LEFT JOIN public."Tros" t ON t."Id" = h."TroId"
            LEFT JOIN public."HopDongs" hd ON hd."Id" = h."HopDongId"
            LEFT JOIN public."ChiSoDienNuocs" c ON c."Id" = h."ChiSoDienNuocId"
            WHERE h."Id" > @afterId ORDER BY h."Id" LIMIT 20000;
            """, connection))
        {
            command.Parameters.AddWithValue("afterId", lastScannedIds["HoaDons"]);
        await using (var reader = await command.ExecuteReaderAsync(cancellationToken))
            while (await reader.ReadAsync(cancellationToken))
            {
                var total = D(reader, 3); var rent = D(reader, 4); var delta = D(reader, 15);
                var mismatch = !reader.IsDBNull(2) && (reader.IsDBNull(12) || reader.GetInt32(12) != reader.GetInt32(1));
                var duplicates = reader.GetInt64(16); var rules = new List<Finding>();
                if (delta > Math.Max(1, total * .01)) rules.Add(new("INVOICE_TOTAL_MISMATCH", .98, "Tổng hóa đơn khác tổng tiền phòng, điện, nước và dịch vụ."));
                if (mismatch) rules.Add(new("INVOICE_CONTRACT_ROOM_MISMATCH", .99, "Hóa đơn và hợp đồng tham chiếu hai phòng khác nhau."));
                if (reader.IsDBNull(2)) rules.Add(new("INVOICE_MISSING_CONTRACT", .96, "Hóa đơn chưa gắn với hợp đồng thuê."));
                if (duplicates > 1) rules.Add(new("DUPLICATE_ROOM_MONTH_INVOICE", .99, "Có nhiều hóa đơn cho cùng phòng và kỳ tháng."));
                if (total < 0 || rent < 0 || D(reader, 5) < 0 || D(reader, 6) < 0 || D(reader, 7) < 0)
                    rules.Add(new("NEGATIVE_INVOICE_AMOUNT", 1, "Hóa đơn có tổng tiền hoặc một khoản thành phần bị âm."));
                records.Add(Make("HoaDons", reader.GetInt32(0), reader.GetDateTime(8), rules,
                    total, D(reader, 5), D(reader, 6), rent, D(reader, 11), D(reader, 10), D(reader, 13), D(reader, 14), 0,
                    total / Math.Max(rent, 1), 0, delta / Math.Max(Math.Abs(total), 1), mismatch, duplicates - 1));
            }
        }

        await using (var command = new NpgsqlCommand("""
            SELECT c."Id", c."DienTieuThu", c."NuocTieuThu", t."Gia", t."DienTich",
                   abs((c."ChiSoDienMoi" - c."ChiSoDienCu") - c."DienTieuThu") AS electric_delta,
                   abs((c."ChiSoNuocMoi" - c."ChiSoNuocCu") - c."NuocTieuThu") AS water_delta, c."NgayNhap",
                   c."ChiSoDienCu", c."ChiSoDienMoi", c."ChiSoNuocCu", c."ChiSoNuocMoi",
                   c."TroId", c."Thang", c."Nam",
                   (SELECT string_agg(h."Id"::text, ', ' ORDER BY h."Id")
                    FROM public."HoaDons" h WHERE h."ChiSoDienNuocId" = c."Id") AS invoice_ids
            FROM public."ChiSoDienNuocs" c LEFT JOIN public."Tros" t ON t."Id" = c."TroId"
            WHERE c."Id" > @afterId ORDER BY c."Id" LIMIT 20000;
            """, connection))
        {
            command.Parameters.AddWithValue("afterId", lastScannedIds["ChiSoDienNuocs"]);
        await using (var reader = await command.ExecuteReaderAsync(cancellationToken))
            while (await reader.ReadAsync(cancellationToken))
            {
                var electricDelta = D(reader, 5); var waterDelta = D(reader, 6);
                var usageScale = Math.Max(Math.Max(D(reader, 1), D(reader, 2)), 1); var rules = new List<Finding>();
                if (electricDelta > 0)
                    rules.Add(new("ELECTRIC_METER_MISMATCH", .98,
                        $"Điện: chỉ số mới {D(reader, 9):N0} - chỉ số cũ {D(reader, 8):N0} = {D(reader, 9) - D(reader, 8):N0}, nhưng mức tiêu thụ lưu là {D(reader, 1):N0} (lệch {electricDelta:N0})."));
                if (waterDelta > 0)
                    rules.Add(new("WATER_METER_MISMATCH", .98,
                        $"Nước: chỉ số mới {D(reader, 11):N0} - chỉ số cũ {D(reader, 10):N0} = {D(reader, 11) - D(reader, 10):N0}, nhưng mức tiêu thụ lưu là {D(reader, 2):N0} (lệch {waterDelta:N0})."));
                if (D(reader, 1) < 0 || D(reader, 2) < 0)
                    rules.Add(new("NEGATIVE_UTILITY_USAGE", .99, "Lượng điện hoặc nước tiêu thụ bị ghi âm."));
                if (D(reader, 9) < D(reader, 8) || D(reader, 11) < D(reader, 10))
                    rules.Add(new("METER_READING_ROLLBACK", .98, "Chỉ số đồng hồ mới nhỏ hơn chỉ số cũ; cần kiểm tra nhập nhầm hoặc thay đồng hồ."));
                if (D(reader, 1) > 10000 || D(reader, 2) > 1000)
                    rules.Add(new("UTILITY_USAGE_EXTREME", .88, "Lượng điện hoặc nước vượt ngưỡng kiểm tra rất cao trong một kỳ."));
                var sourceId = reader.GetInt32(0);
                var invoiceIds = reader.IsDBNull(15) ? "chưa liên kết hóa đơn" : $"hóa đơn #{reader.GetString(15)}";
                var context = $"Bản ghi chỉ số #{sourceId}, phòng ID {reader.GetInt32(12)}, kỳ {reader.GetInt32(13):D2}/{reader.GetInt32(14)}; {invoiceIds}.";
                for (var index = 0; index < rules.Count; index++)
                    rules[index] = rules[index] with { Detail = $"{context} {rules[index].Detail}" };
                records.Add(Make("ChiSoDienNuocs", sourceId, reader.GetDateTime(7), rules,
                    D(reader, 1) + D(reader, 2), 0, 0, D(reader, 3), 0, D(reader, 4), D(reader, 1), D(reader, 2), 0,
                    0, Math.Max(electricDelta, waterDelta) / usageScale, 0, false, 0));
            }
        }

        await using (var command = new NpgsqlCommand("""
            SELECT y."Id", y."ChiPhiSuaChua", y."NgayGui", y."NgayHoanThanh", t."Gia", t."DienTich",
                   (SELECT COUNT(*) FROM public."YeuCauSuaChuas" y2 WHERE y2."TroId" = y."TroId" AND y2."Id" <> y."Id"
                    AND y2."NgayGui" >= y."NgayGui" - INTERVAL '30 days' AND y2."NgayGui" <= y."NgayGui") AS recent_repairs
            FROM public."YeuCauSuaChuas" y LEFT JOIN public."Tros" t ON t."Id" = y."TroId"
            WHERE y."Id" > @afterId ORDER BY y."Id" LIMIT 20000;
            """, connection))
        {
            command.Parameters.AddWithValue("afterId", lastScannedIds["YeuCauSuaChuas"]);
        await using (var reader = await command.ExecuteReaderAsync(cancellationToken))
            while (await reader.ReadAsync(cancellationToken))
            {
                var cost = D(reader, 1); var rent = D(reader, 4); var start = reader.GetDateTime(2);
                var finish = reader.IsDBNull(3) ? DateTime.Now : reader.GetDateTime(3);
                var duration = Math.Max(0, (finish - start).TotalDays); var recent = reader.GetInt64(6); var rules = new List<Finding>();
                if (rent > 0 && cost > rent * 3) rules.Add(new("REPAIR_COST_SPIKE", .88, "Chi phí sửa chữa lớn hơn ba lần giá thuê tháng."));
                if (cost < 0) rules.Add(new("NEGATIVE_REPAIR_COST", .99, "Chi phí sửa chữa bị ghi âm."));
                if (!reader.IsDBNull(3) && finish < start) rules.Add(new("INVALID_REPAIR_DATES", .99, "Ngày hoàn thành sớm hơn ngày gửi yêu cầu."));
                if (duration > 180) rules.Add(new("REPAIR_DURATION_SPIKE", .82, "Yêu cầu sửa chữa kéo dài quá 180 ngày."));
                if (recent >= 5) rules.Add(new("REPEATED_REPAIR_REQUESTS", .80, $"Có {recent + 1} yêu cầu sửa chữa trong 30 ngày."));
                records.Add(Make("YeuCauSuaChuas", reader.GetInt32(0), start, rules, cost, 0, 0, rent, 0, D(reader, 5), 0, 0, duration,
                    cost / Math.Max(rent, 1), 0, 0, false, recent));
            }
        }

        await using (var command = new NpgsqlCommand("""
            SELECT h."Id", h."NgayBatDau", h."NgayKetThuc", h."GiaThueHangThang", h."TienCoc", h."TrangThai",
                   t."Gia", t."DienTich",
                   (SELECT COUNT(*) FROM public."HopDongs" h2 WHERE h2."TroId" = h."TroId" AND h2."Id" <> h."Id"
                    AND h2."NgayBatDau" < h."NgayKetThuc" AND h2."NgayKetThuc" > h."NgayBatDau"
                    AND h2."TrangThai" = 'DangHieuLuc') AS overlap_count
            FROM public."HopDongs" h LEFT JOIN public."Tros" t ON t."Id" = h."TroId"
            WHERE h."Id" > @afterId ORDER BY h."Id" LIMIT 20000;
            """, connection))
        {
            command.Parameters.AddWithValue("afterId", lastScannedIds["HopDongs"]);
        await using (var reader = await command.ExecuteReaderAsync(cancellationToken))
            while (await reader.ReadAsync(cancellationToken))
            {
                var start = reader.GetDateTime(1); var end = reader.GetDateTime(2); var rent = D(reader, 3);
                var deposit = D(reader, 4); var roomRent = D(reader, 6); var duration = Math.Max(0, (end - start).TotalDays);
                var overlap = reader.GetInt64(8); var rules = new List<Finding>();
                if (overlap > 0) rules.Add(new("OVERLAPPING_ACTIVE_CONTRACTS", .98, $"Phòng có {overlap} hợp đồng hiệu lực chồng lấn."));
                if (rent <= 0) rules.Add(new("INVALID_CONTRACT_RENT", .99, "Giá thuê hợp đồng không dương."));
                if (deposit < 0) rules.Add(new("NEGATIVE_CONTRACT_DEPOSIT", .99, "Tiền cọc trong hợp đồng bị ghi âm."));
                if (end < start) rules.Add(new("INVALID_CONTRACT_DATES", .99, "Ngày kết thúc hợp đồng sớm hơn ngày bắt đầu."));
                if (rent > 0 && deposit > rent * 12) rules.Add(new("UNUSUAL_DEPOSIT", .82, "Tiền cọc vượt quá 12 tháng tiền thuê."));
                if (roomRent > 0 && Math.Abs(rent - roomRent) > roomRent * 5) rules.Add(new("CONTRACT_ROOM_RENT_MISMATCH", .86, "Giá hợp đồng chênh lệch lớn so với giá niêm yết."));
                records.Add(Make("HopDongs", reader.GetInt32(0), start, rules, rent, 0, 0, rent, deposit, D(reader, 7), 0, 0, duration,
                    deposit / Math.Max(rent, 1), 0, 0, false, overlap));
            }
        }
        return records;
    }

    private BusinessRecord Make(string source, int id, DateTime at, List<Finding> rules,
        double amount, double electricCharge, double waterCharge, double rent, double deposit, double area,
        double electricUsage, double waterUsage, double duration, double amountToRent, double utilityError,
        double componentMismatch, bool roomMismatch, double overlap)
    {
        var features = new double[FeatureNames.Length];
        var type = Array.IndexOf(Sources, source); if (type >= 0) features[type] = 1;
        var values = new[]
        {
            PositiveLog(amount), PositiveLog(electricCharge), PositiveLog(waterCharge), PositiveLog(rent),
            PositiveLog(deposit), PositiveLog(area), PositiveLog(electricUsage), PositiveLog(waterUsage),
            PositiveLog(duration), Math.Clamp(amountToRent, 0, 100), Math.Clamp(utilityError, 0, 100),
            Math.Clamp(componentMismatch, 0, 100), roomMismatch ? 1d : 0d, Math.Clamp(overlap, 0, 100)
        };
        Array.Copy(values, 0, features, Sources.Length, values.Length);
        return new BusinessRecord(source, id.ToString(), at, features, rules,
            rules.Count == 0 ? 0 : rules.Max(rule => rule.Score));
    }

    private async Task<NativeAiArtifact> TrainAsync(List<BusinessRecord> records, CancellationToken cancellationToken)
    {
        var clean = records.Where(record => record.RuleScore < .75).OrderBy(record => record.OccurredAt).ToArray();
        if (clean.Length < 50) throw new InvalidOperationException($"Cần tối thiểu 50 bản ghi sạch để huấn luyện; hiện có {clean.Length}.");
        var rows = clean.Select(record => record.Features).ToArray();
        var split = Math.Clamp((int)(rows.Length * .8), 1, rows.Length - 1);
        var center = ColumnQuantile(rows.Take(split).ToArray(), .5); var scale = InterquartileScale(rows.Take(split).ToArray());
        var normalized = rows.Select(row => Normalize(row, center, scale)).ToArray();
        var network = NativeDenseNetwork.Create([18, 48, 24, 6, 24, 48, 18], 44);
        var trainingLoss = network.Train(normalized.Take(split).ToArray(), normalized.Take(split).ToArray(),
            epochs: 45, learningRate: .001, maxRows: 2500, cancellationToken);
        var errors = normalized.Skip(split).Select(row => Mse(network.Predict(row), row)).Order().ToArray();
        var validationLoss = errors.Average();
        var artifact = new NativeAiArtifact
        {
            ModelName = ModelName, ModelVersion = ModelVersion, TrainedAtUtc = DateTime.UtcNow,
            TrainingRows = split, ValidationLoss = validationLoss, Center = center, Scale = scale,
            Threshold = Math.Max(Quantile(errors, .99), 1e-8), Network = network,
            Metrics = new Dictionary<string, object?> { ["training_mse"] = trainingLoss, ["validation_mse"] = validationLoss, ["threshold_quantile"] = .99, ["clean_rows"] = clean.Length }
        };
        await _models.SaveAsync(ArtifactFile, artifact, cancellationToken);
        await RegisterModelAsync(artifact, cancellationToken);
        return artifact;
    }

    private async Task<bool> SaveAnomalyAsync(BusinessRecord record, double score, double error,
        NativeAiArtifact? artifact, double learnedScore, CancellationToken cancellationToken)
    {
        var type = record.Findings.FirstOrDefault()?.Type ?? "DEEP_LEARNING_OUTLIER";
        var explanation = JsonSerializer.Serialize(new
        {
            summary = record.Findings.Select(finding => finding.Detail),
            rule_findings = record.Findings,
            autoencoder_score = Math.Round(learnedScore, 6), reconstruction_error = Math.Round(error, 8),
            feature_values = FeatureNames.Select((name, index) => new { name, value = record.Features[index] }).ToDictionary(item => item.name, item => item.value)
        });
        await using var connection = await OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        await using var insert = new NpgsqlCommand("""
            INSERT INTO ai."BusinessAnomalies" ("SourceTable", "SourceId", "AnomalyType", "AnomalyScore", "Explanation", "ModelName", "ModelVersion", "ReviewStatus")
            SELECT @source, @id, @type, @score, CAST(@explanation AS jsonb), @name, @version, 'PENDING'
            WHERE NOT EXISTS (SELECT 1 FROM ai."BusinessAnomalies" WHERE "SourceTable" = @source AND "SourceId" = @id AND "AnomalyType" = @type);
            """, connection, transaction);
        insert.Parameters.AddWithValue("source", record.Source); insert.Parameters.AddWithValue("id", record.SourceId);
        insert.Parameters.AddWithValue("type", type); insert.Parameters.AddWithValue("score", (decimal)Math.Clamp(score, 0, 1));
        insert.Parameters.AddWithValue("explanation", explanation);
        insert.Parameters.AddWithValue("name", artifact is null ? "house88-business-anomaly-rules" : ModelName);
        insert.Parameters.AddWithValue("version", artifact?.ModelVersion ?? "business-rules-fallback-v1");
        var inserted = await insert.ExecuteNonQueryAsync(cancellationToken) > 0;
        await transaction.CommitAsync(cancellationToken); return inserted;
    }

    private static string FormatExplanation(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
                return "Nội dung giải thích cũ không đúng định dạng. Hãy đối chiếu bản ghi nguồn.";
            var explanations = new List<string>();
            if (root.TryGetProperty("summary", out var summary) && summary.ValueKind == JsonValueKind.Array)
                explanations.AddRange(summary.EnumerateArray()
                    .Where(item => item.ValueKind == JsonValueKind.String)
                    .Select(item => item.GetString()!)
                    .Where(item => !string.IsNullOrWhiteSpace(item)));
            if (explanations.Count == 0 && root.TryGetProperty("rule_findings", out var findings) && findings.ValueKind == JsonValueKind.Array)
                explanations.AddRange(findings.EnumerateArray()
                    .Where(item => item.ValueKind == JsonValueKind.Object && item.TryGetProperty("detail", out _))
                    .Select(item => item.GetProperty("detail").GetString() ?? "")
                    .Where(item => !string.IsNullOrWhiteSpace(item)));

            var lines = explanations.Distinct(StringComparer.Ordinal).Select(item => "• " + item).ToList();
            if (lines.Count == 0)
                lines.Add("• AI nhận thấy bản ghi khác với dữ liệu thông thường; nên đối chiếu lại chứng từ gốc.");
            if (root.TryGetProperty("autoencoder_score", out var score) && score.ValueKind == JsonValueKind.Number && score.TryGetDouble(out var scoreValue))
                lines.Add($"Điểm bất thường do AI phát hiện: {scoreValue:P1}.");
            return string.Join(Environment.NewLine, lines);
        }
        catch (JsonException)
        {
            return "Không đọc được nội dung giải thích cũ. Hãy mở bản ghi nguồn để đối chiếu dữ liệu.";
        }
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
            VALUES (@name, @version, 'BUSINESS_ANOMALY', @uri, @sha, TRUE, CAST(@metrics AS jsonb))
            ON CONFLICT ("ModelName", "ModelVersion") DO UPDATE SET "ArtifactUri" = EXCLUDED."ArtifactUri",
                "ArtifactSha256" = EXCLUDED."ArtifactSha256", "IsActive" = TRUE, "Metrics" = EXCLUDED."Metrics";
            """, connection, transaction);
        command.Parameters.AddWithValue("name", ModelName); command.Parameters.AddWithValue("version", ModelVersion);
        command.Parameters.AddWithValue("uri", uri); command.Parameters.AddWithValue("sha", sha);
        command.Parameters.AddWithValue("metrics", JsonSerializer.Serialize(artifact.Metrics));
        await command.ExecuteNonQueryAsync(cancellationToken); await transaction.CommitAsync(cancellationToken);
    }

    private async Task<NpgsqlConnection> OpenAsync(CancellationToken cancellationToken)
    {
        var connection = new NpgsqlConnection(PostgresConnectionFactory.ResolveNpgsqlConnectionString(_configuration));
        await connection.OpenAsync(cancellationToken);
        try { await PostgresRlsContext.ApplyAsync(connection, User, cancellationToken); }
        catch { await connection.DisposeAsync(); throw; }
        return connection;
    }
    private static double D(NpgsqlDataReader reader, int ordinal) => reader.IsDBNull(ordinal) ? 0 : Convert.ToDouble(reader.GetValue(ordinal));
    private static double PositiveLog(double value) => Math.Log(1d + Math.Max(0, value));
    private static double[] Normalize(double[] row, double[] center, double[] scale) => row.Select((v, i) => Math.Clamp((v - center[i]) / Math.Max(scale[i], 1e-8), -8, 8)).ToArray();
    private static double Mse(double[] left, double[] right) => left.Select((value, index) => Math.Pow(value - right[index], 2)).Average();
    private static double[] ColumnQuantile(double[][] rows, double q) => Enumerable.Range(0, rows[0].Length).Select(column => Quantile(rows.Select(row => row[column]).Order().ToArray(), q)).ToArray();
    private static double[] InterquartileScale(double[][] rows)
    {
        var q25 = ColumnQuantile(rows, .25); var q75 = ColumnQuantile(rows, .75);
        return q25.Select((value, index) => q75[index] - value < 1e-5 ? 1 : q75[index] - value).ToArray();
    }
    private static double Quantile(double[] sorted, double q)
    {
        if (sorted.Length == 0) return 0;
        var position = (sorted.Length - 1) * Math.Clamp(q, 0, 1); var low = (int)Math.Floor(position); var high = (int)Math.Ceiling(position);
        return sorted[low] + (sorted[high] - sorted[low]) * (position - low);
    }
    private static bool IsDatabaseError(Exception exception) => exception is NpgsqlException or InvalidOperationException or ArgumentException;
    private sealed record Finding(string Type, double Score, string Detail);
    private sealed record BusinessRecord(string Source, string SourceId, DateTime OccurredAt, double[] Features, List<Finding> Findings, double RuleScore);
}
