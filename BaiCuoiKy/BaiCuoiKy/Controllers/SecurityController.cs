using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using BaiCuoiKy.Models;
using BaiCuoiKy.Models.Ai;
using BaiCuoiKy.Services;
using BaiCuoiKy.Services.Ai;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using NpgsqlTypes;

namespace BaiCuoiKy.Controllers;

[Authorize(Roles = "Admin")]
public sealed class SecurityController : Controller
{
    internal const string ModelName = "house88-security-autoencoder-aspnet";
    internal const string ModelVersion = "security-ae-csharp-v3";
    internal const string ArtifactFile = "security-autoencoder-v3.json";
    internal const double AlertThreshold = 0.65;

    // Tài khoản Admin đặc biệt được miễn trừ hoàn toàn khỏi phạm vi quét và hiển thị
    internal const string SpecialAdminEmail = "admin@gmail.com";

    // Các Claim quản lý trạng thái bảo mật của AI trên tài khoản
    internal const string ClaimSecurityStage = "ai:security:stage";
    internal const string ClaimLockoutHistoryEnd = "ai:security:last_1h_lockout_end";

    internal const string StageLocked1Hour = "LOCKED_1_HOUR";
    internal const string StageLocked1Day = "LOCKED_1_DAY";
    internal const string StageLocked3Days = "LOCKED_3_DAYS";

    private static readonly Regex EmailExtractRegex = new(
        @"[a-zA-Z0-9._%+\-]+@[a-zA-Z0-9.\-]+\.[a-zA-Z]{2,}",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private readonly IConfiguration _configuration;
    private readonly AppDbContext _appDbContext;
    private readonly NativeAiModelStore _models;
    private readonly ILogger<SecurityController> _logger;
    private readonly UserManager<ApplicationUser> _userManager;

    public SecurityController(
        IConfiguration configuration,
        AppDbContext appDbContext,
        NativeAiModelStore models,
        ILogger<SecurityController> logger,
        UserManager<ApplicationUser> userManager)
    {
        _configuration = configuration;
        _appDbContext = appDbContext;
        _models = models;
        _logger = logger;
        _userManager = userManager;
    }

    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var model = new SecurityDashboardModel();
        try
        {
            await EnsureModelTrainedInternalAsync(_configuration, _models, User, cancellationToken);
            model.ModelStatus = "AI bảo mật (security)";

            var adminIds = (await GetProtectedAdminIdentifiersInternalAsync(_userManager)).ToArray();
            await using var connection = await OpenInternalAsync(_configuration, User, cancellationToken);

            // Đảm bảo dọn sạch mọi cảnh báo/sự kiện của Admin trước khi hiển thị lên View
            await CleanupAdminRecordsAsync(connection, null, adminIds, cancellationToken);

            await using (var command = new NpgsqlCommand("""
                SELECT COUNT(*) FROM ai."SecurityEvents"
                WHERE "ProcessingStatus" IN ('PENDING', 'ERROR')
                  AND "ProcessingAttempts" < 5
                  AND ("UserId" IS NULL OR NOT ("UserId" = ANY(@adminIds)));
                """, connection))
            {
                command.Parameters.AddWithValue("adminIds", NpgsqlDbType.Array | NpgsqlDbType.Text, adminIds);
                model.PendingEvents = Convert.ToInt32(await command.ExecuteScalarAsync(cancellationToken));
            }

            await using (var command = new NpgsqlCommand("""
                SELECT COUNT(*) FROM ai."SecurityAlerts"
                WHERE "TrangThaiXuLy" = 'CHUA_XU_LY'
                  AND ("UserId" IS NULL OR NOT ("UserId" = ANY(@adminIds)));
                """, connection))
            {
                command.Parameters.AddWithValue("adminIds", NpgsqlDbType.Array | NpgsqlDbType.Text, adminIds);
                model.UnreviewedAlerts = Convert.ToInt32(await command.ExecuteScalarAsync(cancellationToken));
            }

            await using var alerts = new NpgsqlCommand("""
                SELECT "Id", "EventId", "UserId", "LoaiHanhVi", "RiskScore", "MucDoCanhBao",
                       "TrangThaiXuLy", "NguyenNhanGiaiThich", "KhuyenNghi", "ThoiGianPhatHien"
                FROM ai."SecurityAlerts"
                WHERE "UserId" IS NULL OR NOT ("UserId" = ANY(@adminIds))
                ORDER BY "ThoiGianPhatHien" DESC, "Id" DESC LIMIT 200;
                """, connection);
            alerts.Parameters.AddWithValue("adminIds", NpgsqlDbType.Array | NpgsqlDbType.Text, adminIds);

            await using var reader = await alerts.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                model.Alerts.Add(new SecurityAlertRow
                {
                    Id = reader.GetInt64(0),
                    EventId = reader.IsDBNull(1) ? null : reader.GetInt64(1),
                    UserId = reader.IsDBNull(2) ? null : reader.GetString(2),
                    Kind = reader.GetString(3),
                    RiskScore = reader.GetDecimal(4),
                    Severity = reader.GetString(5),
                    Status = reader.GetString(6),
                    Explanation = reader.GetString(7),
                    ActionAdvice = reader.IsDBNull(8) ? null : reader.GetString(8),
                    DetectedAt = reader.GetDateTime(9)
                });
            }
        }
        catch (Exception exception) when (IsDatabaseError(exception) || exception is InvalidDataException or JsonException or IOException)
        {
            _logger.LogError(exception, "Could not load AI #1 security screen from PostgreSQL.");
            model.Notice = "Không đọc được schema ai. Hãy kiểm tra kết nối PostgreSQL và chạy AI.sql.";
        }
        return View(model);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ProcessPending(CancellationToken cancellationToken)
    {
        try
        {
            var processed = await ProcessBatchInternalAsync(
                _configuration, _models, _appDbContext, _userManager, _logger, User, cancellationToken);
            TempData["AiNotice"] = $"AI Bot bảo mật đã tự động phân tích và xử lý {processed} sự kiện.";
        }
        catch (Exception exception) when (IsDatabaseError(exception) || exception is InvalidDataException or JsonException or IOException)
        {
            _logger.LogError(exception, "AI #1 could not process pending security events.");
            TempData["AiError"] = "Không xử lý được sự kiện. Kiểm tra PostgreSQL và cấu trúc AI.sql.";
        }
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Train(CancellationToken cancellationToken)
    {
        try
        {
            var trained = await TrainInternalAsync(_configuration, _models, User, cancellationToken);
            TempData["AiNotice"] = $"Đã huấn luyện mạng học sâu Autoencoder bảo mật với {trained.TrainingRows} mẫu bình thường.";
        }
        catch (Exception exception) when (IsDatabaseError(exception) || exception is InvalidOperationException or IOException)
        {
            _logger.LogError(exception, "AI #1 security model training failed.");
            TempData["AiError"] = exception is InvalidOperationException
                ? exception.Message
                : "Huấn luyện thất bại; kiểm tra dữ liệu bình thường đã duyệt và PostgreSQL.";
        }
        return RedirectToAction(nameof(Index));
    }

    // =========================================================================
    // CÁC PHƯƠNG THỨC LÕI DÙNG CHUNG CHO CẢ CONTROLLER VÀ BACKGROUND WORKER
    // =========================================================================

    internal static async Task<NativeAiArtifact?> EnsureModelTrainedInternalAsync(
        IConfiguration configuration,
        NativeAiModelStore models,
        ClaimsPrincipal? principal,
        CancellationToken cancellationToken)
    {
        var artifact = await models.LoadAsync(ArtifactFile, cancellationToken);
        if (artifact is null || artifact.TrainedAtUtc < DateTime.UtcNow.AddDays(-7))
        {
            try
            {
                artifact = await TrainInternalAsync(configuration, models, principal, cancellationToken);
            }
            catch (InvalidOperationException)
            {
                artifact ??= await models.LoadAsync(ArtifactFile, cancellationToken);
            }
        }
        return artifact;
    }

    internal static async Task<int> ProcessBatchInternalAsync(
        IConfiguration configuration,
        NativeAiModelStore models,
        AppDbContext appDbContext,
        UserManager<ApplicationUser> userManager,
        ILogger logger,
        ClaimsPrincipal? principal,
        CancellationToken cancellationToken)
    {
        var artifact = await models.LoadAsync(ArtifactFile, cancellationToken);
        var adminSet = await GetProtectedAdminIdentifiersInternalAsync(userManager);
        var adminIds = adminSet.ToArray();

        await using var connection = await OpenInternalAsync(configuration, principal, cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        // Bỏ qua sự kiện của Admin và xóa mọi cảnh báo cũ của Admin nếu có
        await CleanupAdminRecordsAsync(connection, transaction, adminIds, cancellationToken);

        var events = new List<SecurityEventInput>();

        // Đọc TOÀN BỘ các cột (SELECT *) để lấy thêm Metadata/Json/Email nếu bảng SecurityEvents có lưu
        await using (var command = new NpgsqlCommand("""
            SELECT *
            FROM ai."SecurityEvents"
            WHERE "ProcessingStatus" IN ('PENDING', 'ERROR')
              AND "ProcessingAttempts" < 5
              AND ("UserId" IS NULL OR NOT ("UserId" = ANY(@adminIds)))
            ORDER BY "OccurredAt", "Id" FOR UPDATE SKIP LOCKED LIMIT 500;
            """, connection, transaction))
        {
            command.Parameters.AddWithValue("adminIds", NpgsqlDbType.Array | NpgsqlDbType.Text, adminIds);
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
                events.Add(new SecurityEventInput(reader));
        }

        if (events.Count == 0)
        {
            await transaction.CommitAsync(cancellationToken);
            return 0;
        }

        foreach (var item in events)
        {
            ApplicationUser? user = null;
            IList<Claim> claims = Array.Empty<Claim>();
            var had1HourLockoutRecently = false;

            // 1. TÌM TÀI KHOẢN & EMAIL NGAY CẢ KHI CHƯA ĐĂNG NHẬP VÀO HỆ THỐNG
            var resolvedIdentifier = await ResolveTargetAccountIdentifierAsync(
                userManager,
                item);

            user = resolvedIdentifier.User;
            var candidateEmailOrId = resolvedIdentifier.EmailOrIdentifier;

            if (!string.IsNullOrWhiteSpace(candidateEmailOrId) && adminSet.Contains(candidateEmailOrId))
            {
                await MarkEventProcessedAsync(connection, transaction, item.Id, 0d, cancellationToken);
                continue;
            }

            if (user is not null && await IsProtectedAdminInternalAsync(userManager, user))
            {
                adminSet.Add(user.Id);
                if (!string.IsNullOrWhiteSpace(user.Email)) adminSet.Add(user.Email);
                await MarkEventProcessedAsync(connection, transaction, item.Id, 0d, cancellationToken);
                continue;
            }

            if (user is not null)
            {
                claims = await userManager.GetClaimsAsync(user);
                var currentStage = claims.FirstOrDefault(c => c.Type == ClaimSecurityStage)?.Value;
                var last1hLockoutStr = claims.FirstOrDefault(c => c.Type == ClaimLockoutHistoryEnd)?.Value;

                // Kiểm tra xem tài khoản đã từng bị khóa 1 giờ trước đó và hiện đã hết hạn 1 giờ
                had1HourLockoutRecently =
                    currentStage == StageLocked1Hour &&
                    DateTimeOffset.TryParse(last1hLockoutStr, out var last1hEnd) &&
                    last1hEnd <= DateTimeOffset.UtcNow &&
                    last1hEnd > DateTimeOffset.UtcNow.AddDays(-7);

            }

            if (user is not null && IsReviewActivity(item))
            {
                item.RecentReviewsInOneMinute = await CountRecentReviewsInternalAsync(
                    appDbContext, connection, transaction, user.Id, item.OccurredAt, 1, cancellationToken);
            }

            // 2. Trích xuất vector 48 chiều và chạy qua mạng Học sâu Autoencoder
            var features = Features(item);
            double modelScore;
            double? reconstructionError = null;

            if (artifact is not null)
            {
                var normalized = Normalize(features, artifact.Center, artifact.Scale);
                reconstructionError = Mse(artifact.Network.Predict(normalized), normalized);
                modelScore = Math.Clamp(0.5 + 0.25 * reconstructionError.Value / Math.Max(artifact.Threshold, 1e-8), 0, 1);
            }
            else
            {
                reconstructionError = features.Take(16).Select(v => v * v).Average();
                modelScore = Math.Clamp(Math.Tanh(reconstructionError.Value / 4.0), 0, 1);
            }

            // 3. Phân tích ngữ cảnh đe dọa kết hợp đầu ra mạng Học sâu
            item.IsSuspicious = item.IsSuspicious ||
                                modelScore >= AlertThreshold ||
                                item.RequestsPerMinute >= 20 ||
                                item.DistinctRoutes >= 10;
            var threatAnalysis = AnalyzeThreatScenario(
                item,
                modelScore,
                reconstructionError,
                had1HourLockoutRecently,
                resolvedIdentifier.AccessFailedCountFromDb);

            var finalScore = Math.Clamp(threatAnalysis.RiskScore, 0, 1);

            if (finalScore >= AlertThreshold)
            {
                var effectiveAlertUserId = !string.IsNullOrWhiteSpace(user?.Email)
                    ? user.Email
                    : (!string.IsNullOrWhiteSpace(candidateEmailOrId) ? candidateEmailOrId : user?.Id);

                if (await HasRecentIncidentAlertAsync(
                        connection,
                        transaction,
                        item,
                        threatAnalysis.Kind,
                        effectiveAlertUserId,
                        user?.Id,
                        cancellationToken))
                {
                    await MarkEventProcessedAsync(connection, transaction, item.Id, modelScore, cancellationToken);
                    continue;
                }

                var severity = GetSeverity(finalScore);
                var containmentResult = await ApplyAutomaticContainmentInternalAsync(
                    userManager,
                    connection,
                    transaction,
                    appDbContext,
                    item,
                    user,
                    claims,
                    threatAnalysis,
                    finalScore,
                    candidateEmailOrId,
                    resolvedIdentifier.AccessFailedCountFromDb,
                    cancellationToken);

                if (containmentResult.IsAdminSkipped)
                {
                    await MarkEventProcessedAsync(connection, transaction, item.Id, modelScore, cancellationToken);
                    continue;
                }

                // Ưu tiên lưu Email hoặc User.Id để trang Admin luôn hiển thị đúng tên Email của tài khoản đó
                // Cập nhật ngược lại UserId cho sự kiện SecurityEvents nếu ban đầu bị NULL
                if (string.IsNullOrWhiteSpace(item.UserId) && !string.IsNullOrWhiteSpace(effectiveAlertUserId))
                {
                    await using var updateEventUserCmd = new NpgsqlCommand("""
                        UPDATE ai."SecurityEvents"
                        SET "UserId" = @uid
                        WHERE "Id" = @id AND "UserId" IS NULL;
                        """, connection, transaction);
                    updateEventUserCmd.Parameters.AddWithValue("uid", effectiveAlertUserId);
                    updateEventUserCmd.Parameters.AddWithValue("id", item.Id);
                    await updateEventUserCmd.ExecuteNonQueryAsync(cancellationToken);
                }

                var evidence = JsonSerializer.Serialize(new
                {
                    username = user?.Email ?? user?.UserName ?? candidateEmailOrId,
                    account_email = user?.Email ?? candidateEmailOrId,
                    user_id = user?.Id,
                    model_score = modelScore,
                    reconstruction_error = reconstructionError,
                    is_suspicious = item.IsSuspicious,
                    nlp_is_spam = item.NlpIsSpam,
                    nlp_spam_score = item.NlpSpamScore,
                    reviews_in_1m = item.RecentReviewsInOneMinute,
                    scenario_category = threatAnalysis.Category,
                    severity_level = severity,
                    failed_login_count_5m = Math.Max(item.FailedLogins, resolvedIdentifier.AccessFailedCountFromDb),
                    request_count_1m = item.RequestsPerMinute,
                    distinct_routes_10m = item.DistinctRoutes,
                    access_denied_count_5m = item.AccessDenied,
                    rows_returned = item.RowsReturned,
                    target_object = item.TargetObject,
                    route_path = item.RoutePath,
                    off_hours_23h_to_5h = item.OffHours,
                    outside_allowed_scope = item.OutsideScope,
                    ai_bot_action = containmentResult.BotActionSummary
                });

                await using var alert = new NpgsqlCommand("""
                    INSERT INTO ai."SecurityAlerts"
                        ("EventId", "UserId", "LoaiHanhVi", "RiskScore", "NguyenNhanGiaiThich",
                         "YeuCauKichHoatRLS", "TrangThaiXuLy", "MucDoCanhBao", "ModelVersion",
                         "AnomalyScore", "Evidence", "KhuyenNghi")
                    VALUES (@eventId, @userId, @kind, @score, @reason, @requireRls, 'CHUA_XU_LY',
                            @severity, @version, @modelScore, CAST(@evidence AS jsonb), @actionAdvice)
                    ON CONFLICT ("EventId") WHERE "EventId" IS NOT NULL DO NOTHING;
                    """, connection, transaction);

                alert.Parameters.AddWithValue("eventId", item.Id);
                alert.Parameters.AddWithValue("userId", (object?)effectiveAlertUserId ?? DBNull.Value);
                alert.Parameters.AddWithValue("kind", threatAnalysis.Kind);
                alert.Parameters.AddWithValue("score", (decimal)finalScore);
                alert.Parameters.AddWithValue("reason", threatAnalysis.Explanation);
                alert.Parameters.AddWithValue("requireRls", containmentResult.RequireRlsRestriction);
                alert.Parameters.AddWithValue("severity", severity);
                alert.Parameters.AddWithValue("version", artifact?.ModelVersion ?? "aspnet-deep-bot-v3");
                alert.Parameters.AddWithValue("modelScore", modelScore);
                alert.Parameters.AddWithValue("evidence", evidence);
                alert.Parameters.AddWithValue("actionAdvice", containmentResult.AdminMessage);
                await alert.ExecuteNonQueryAsync(cancellationToken);
            }

            await MarkEventProcessedAsync(connection, transaction, item.Id, modelScore, cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
        return events.Count;
    }

    private static async Task<bool> HasRecentIncidentAlertAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        SecurityEventInput item,
        string kind,
        string? emailOrIdentifier,
        string? identityUserId,
        CancellationToken cancellationToken)
    {
        var identifiers = new[] { emailOrIdentifier, identityUserId }
            .Where(value => !string.IsNullOrWhiteSpace(value))
            .Select(value => value!.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
        if (identifiers.Length == 0)
            return false;

        var equivalentKinds = kind switch
        {
            "BRUTE_FORCE_LOGIN" => new[] { kind, "BRUTE_FORCE", "BruteForce" },
            "COMMUNICATION_SEVERE_SPAM" => new[] { kind, "COMMUNICATION_SPAM" },
            _ => new[] { kind }
        };
        var suppressionWindow = kind switch
        {
            "BRUTE_FORCE_LOGIN" => TimeSpan.FromHours(1),
            "REPEATED_FAILED_LOGIN" or "OFF_HOURS_ABNORMAL_LOGIN" or "COMMUNICATION_SEVERE_SPAM" =>
                TimeSpan.FromHours(24),
            _ => TimeSpan.FromMinutes(5)
        };

        await using var command = new NpgsqlCommand("""
            SELECT EXISTS (
                SELECT 1
                FROM ai."SecurityAlerts"
                WHERE "LoaiHanhVi" = ANY(@kinds)
                  AND "UserId" = ANY(@identifiers)
                  AND "ThoiGianPhatHien" >= NOW() - @window
            );
            """, connection, transaction);
        command.Parameters.AddWithValue("kinds", equivalentKinds);
        command.Parameters.AddWithValue("identifiers", identifiers);
        command.Parameters.AddWithValue("window", suppressionWindow);
        return (bool)(await command.ExecuteScalarAsync(cancellationToken) ?? false);
    }

    /// <summary>
    /// Chỉ ánh xạ từ Identity ID/Email chính xác; không suy đoán tài khoản từ bộ đếm của user khác.
    /// </summary>
    private static async Task<(ApplicationUser? User, string? EmailOrIdentifier, int AccessFailedCountFromDb)> ResolveTargetAccountIdentifierAsync(
        UserManager<ApplicationUser> userManager,
        SecurityEventInput item)
    {
        ApplicationUser? user = null;
        string? candidate = string.IsNullOrWhiteSpace(item.UserId) ? null : item.UserId.Trim();

        // Bước 1: Nếu trong cột UserId đã có giá trị (Id, Email hoặc UserName)
        if (!string.IsNullOrWhiteSpace(candidate))
        {
            user = await userManager.FindByIdAsync(candidate)
                   ?? await userManager.FindByEmailAsync(candidate)
                   ?? await userManager.FindByNameAsync(candidate);

            if (user is not null)
            {
                return (user, user.Email ?? user.UserName ?? user.Id, user.AccessFailedCount);
            }
        }

        // Bước 2: Quét Regex tìm địa chỉ Email trong Action, TargetObject, RoutePath hoặc các cột mở rộng (Metadata/Details)
        if (string.IsNullOrWhiteSpace(candidate) || !candidate.Contains('@'))
        {
            var combinedText = $"{item.UserId} {item.Action} {item.TargetObject} {item.RoutePath} {item.ExtraTextPayload}";
            var match = EmailExtractRegex.Match(combinedText);
            if (match.Success)
            {
                var extractedEmail = match.Value.Trim();
                user = await userManager.FindByEmailAsync(extractedEmail)
                       ?? await userManager.FindByNameAsync(extractedEmail);

                if (user is not null)
                {
                    return (user, user.Email ?? extractedEmail, user.AccessFailedCount);
                }

                candidate = extractedEmail;
            }
        }

        return (user, candidate, user?.AccessFailedCount ?? 0);
    }

    /// <summary>
    /// Phân tích kịch bản đe dọa theo đúng quy tắc:
    /// 1. Giờ hành chính: Sai mật khẩu >= 5 lần -> Khóa 1 giờ (75% - 84%).
    /// 2. Tái phạm sau khi hết hạn 1 giờ trước đó: Sai mật khẩu >= 3 lần -> Khóa 1 ngày (85% - 92%).
    /// 3. Khung giờ 23:00–04:59: Sai mật khẩu >= 3 lần và có tín hiệu đáng ngờ -> Khóa 1 ngày.
    /// 4. Spam đánh giá: NLP gắn cờ và có hơn 10 review trong 5 phút -> Ẩn đợt vi phạm, khóa 1 ngày.
    /// 5. Chuyển trang bình thường -> Không bao giờ khóa tài khoản.
    /// </summary>
    private static ThreatAnalysisResult AnalyzeThreatScenario(
        SecurityEventInput item,
        double modelScore,
        double? reconstructionError,
        bool had1HourLockoutRecently,
        int accessFailedCountFromDb)
    {
        var reasons = new List<string>();
        var kind = "ANOMALOUS_BEHAVIOR";
        var category = "GENERAL_ANOMALY";
        var ruleScore = 0d;
        var minBracket = 0d;
        var maxBracket = 1d;

        var actionUpper = $"{item.EventType} {item.Action} {item.RoutePath} {item.TargetObject}".ToUpperInvariant();
        var isWriteOrCreate = new[] { "POST", "CREATE", "INSERT", "ADD", "SEND", "SUBMIT", "GUI", "THEM", "TAO" }.Any(actionUpper.Contains);
        var isLoginFailure = item.FailedLogins > 0 ||
                             (!item.Success && new[] { "LOGIN", "SIGNIN", "AUTH", "PASSWORD", "DANGNHAP" }.Any(actionUpper.Contains));

        // Kết hợp cả bộ đếm FailedLoginCount5m trong SecurityEvents và AccessFailedCount trong AspNetUsers
        var effectiveFailedLogins = isLoginFailure
            ? Math.Max(Math.Max(item.FailedLogins, accessFailedCountFromDb), 1)
            : 0;

        var accessesReviews = new[] { "Reviews", "Comments", "DanhGias", "BinhLuans" }
            .Any(table => HasTable(item.TargetObject, table)) || actionUpper.Contains("REVIEW") || actionUpper.Contains("COMMENT") || actionUpper.Contains("DANHGIA") || actionUpper.Contains("BINHLUAN");

        // =========================================================================
        // MỨC 4: NGHIÊM TRỌNG (Risk: 93% – 100% -> Khóa dài 3 ngày, bật RLS)
        // =========================================================================
        if (item.OutsideScope || item.AccessDenied >= 5)
        {
            kind = "OUT_OF_SCOPE_TRESPASS";
            category = "CRITICAL_TRESPASS";
            ruleScore = 0.98;
            minBracket = 0.93;
            maxBracket = 1.00;
            reasons.Add("Cố ý truy cập trang hoặc dữ liệu ngoài quyền hạn (OutsideScope).");
        }
        // =========================================================================
        // MỨC 3: CAO (Risk: 85% – 92% -> Khóa 1 ngày / 24 giờ)
        // - Spam bình luận và đánh giá -> Khóa 1 ngày + Ẩn toàn bộ spam
        // - Khung giờ 23h-5h sáng: Đăng nhập sai >= 3 lần -> Khóa 1 ngày luôn
        // - Giờ hành chính: Tái phạm đăng nhập sai >= 3 lần sau khi đã hết khóa 1h -> Khóa 1 ngày
        // =========================================================================
        else if (accessesReviews && isWriteOrCreate &&
                 item.RecentReviewsInOneMinute > 5)
        {
            kind = "COMMUNICATION_SEVERE_SPAM";
            category = "HIGH_RISK_COMMUNICATION_SPAM";
            ruleScore = 0.90;
            minBracket = 0.85;
            maxBracket = 0.92;
            reasons.Add($"Phát hiện {item.RecentReviewsInOneMinute} bình luận/đánh giá do tài khoản gửi trong 1 phút (vượt ngưỡng 5). Hệ thống sẽ ẩn nội dung được gửi trong phút vi phạm và khóa tài khoản 24 giờ.");
        }
        else if (item.OffHours && effectiveFailedLogins == 3 && item.IsSuspicious)
        {
            kind = "OFF_HOURS_ABNORMAL_LOGIN";
            category = "HIGH_RISK_ACCOUNT_SECURITY";
            ruleScore = 0.90;
            minBracket = 0.85;
            maxBracket = 0.92;
            reasons.Add($"Nhập sai mật khẩu {effectiveFailedLogins} lần liên tiếp trong khung giờ đêm (23:00–04:59) và AI phát hiện hành vi bất thường. Hệ thống khóa 24 giờ.");
        }
        else if (had1HourLockoutRecently && effectiveFailedLogins == 3)
        {
            kind = "REPEATED_FAILED_LOGIN";
            category = "HIGH_RISK_ACCOUNT_SECURITY";
            ruleScore = 0.89;
            minBracket = 0.85;
            maxBracket = 0.92;
            reasons.Add($"Tái phạm nhập sai mật khẩu {effectiveFailedLogins} lần sau khi đã hết thời gian khóa 1 giờ trước đó. Hệ thống nâng mức phạt lên khóa 1 ngày.");
        }
        // =========================================================================
        // MỨC 2: TRUNG BÌNH (Risk: 75% – 84% -> Khóa ngắn 1 giờ)
        // - Giờ hành chính: Đăng nhập sai >= 5 lần -> Khóa 1 giờ
        // =========================================================================
        else if (!item.OffHours && effectiveFailedLogins == 5)
        {
            kind = "BRUTE_FORCE_LOGIN";
            category = "MEDIUM_RISK_ACCOUNT_SECURITY";
            ruleScore = 0.80;
            minBracket = 0.75;
            maxBracket = 0.84;
            reasons.Add($"Nhập sai mật khẩu {effectiveFailedLogins} lần liên tiếp trong khung giờ ban ngày (05:00–22:59). Hệ thống tạm khóa tài khoản 1 giờ (nếu sau khi hết 1 giờ vẫn tái phạm sai 3 lần sẽ khóa 1 ngày).");
        }
        // =========================================================================
        // MỨC 1: THẤP / CẢNH BÁO (Risk: 65% – 74% -> Không khóa, chỉ cảnh báo Admin)
        // =========================================================================
        double combinedScore;
        if (ruleScore > 0)
        {
            var rawBlend = minBracket + (maxBracket - minBracket) * (0.60 * modelScore + 0.40 * ((ruleScore - minBracket) / Math.Max(maxBracket - minBracket, 1e-4)));
            combinedScore = Math.Clamp(rawBlend, minBracket, maxBracket);
        }
        else
        {
            // Khi người dùng chỉ nhấp chuyển trang bình thường -> Không bao giờ khóa tài khoản
            combinedScore = Math.Min(modelScore, 0.40);
        }

        return new ThreatAnalysisResult(kind, category, combinedScore, string.Join(" ", reasons));
    }

    private static async Task<ContainmentActionResult> ApplyAutomaticContainmentInternalAsync(
        UserManager<ApplicationUser> userManager,
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        AppDbContext appDbContext,
        SecurityEventInput item,
        ApplicationUser? user,
        IList<Claim> claims,
        ThreatAnalysisResult analysis,
        double score,
        string? candidateEmailOrId,
        int accessFailedCountFromDb,
        CancellationToken cancellationToken)
    {
        var displayAccount = user?.Email ?? candidateEmailOrId ?? "Tài khoản chưa tồn tại trong hệ thống";
        var failedCount = Math.Max(item.FailedLogins, accessFailedCountFromDb);

        if (user is null)
        {
            var anonMsg = analysis.Kind switch
            {
                "OFF_HOURS_ABNORMAL_LOGIN" =>
                    $"Tài khoản [{displayAccount}] bị nhập sai mật khẩu {Math.Max(failedCount, 3)} lần trong khung giờ 23h–5h sáng. Đã chặn request và gửi cảnh báo cho Admin.",
                "REPEATED_FAILED_LOGIN" =>
                    $"Tài khoản [{displayAccount}] tái phạm nhập sai mật khẩu {Math.Max(failedCount, 3)} lần. Đã gửi cảnh báo cho Admin.",
                "BRUTE_FORCE_LOGIN" =>
                    $"Tài khoản [{displayAccount}] bị nhập sai mật khẩu {Math.Max(failedCount, 5)} lần liên tiếp trong giờ hành chính. Đã gửi cảnh báo cho Admin.",
                _ =>
                    $"Tài khoản [{displayAccount}] có dấu hiệu bất thường. Đã ghi log cảnh báo gửi về cho Admin."
            };

            return new ContainmentActionResult(
                anonMsg,
                "CANH_BAO_ADMIN",
                RequireRlsRestriction: score >= 0.93);
        }

        // BẢO VỆ ADMIN TUYỆT ĐỐI
        if (await IsProtectedAdminInternalAsync(userManager, user))
        {
            return new ContainmentActionResult("", "", false, IsAdminSkipped: true);
        }

        // =========================================================================
        // 1. MỨC NGHIÊM TRỌNG (Risk: 93% – 100%) -> Khóa dài 3 ngày + Bật RLS
        // =========================================================================
        if (score >= 0.93)
        {
            var lockEnd = DateTimeOffset.UtcNow.AddDays(3);
            await LockAndRevokeSessionInternalAsync(userManager, user, lockEnd);
            await SetUserSecurityClaimInternalAsync(userManager, user, claims, ClaimSecurityStage, StageLocked3Days);
            await SetUserSecurityClaimInternalAsync(
                userManager, user, claims, "ai:security:lockout_reason", analysis.Explanation);

            var detailMessage = analysis.Kind switch
            {
                "OUT_OF_SCOPE_TRESPASS" =>
                    $"Tài khoản [{displayAccount}] cố ý truy cập ngoài quyền hạn (OutsideScope). AI Bot đã ngắt phiên lập tức, kích hoạt chặn RLS trên Database và tạm khóa 3 ngày.",
                _ =>
                    $"Tài khoản [{displayAccount}] vi phạm mức Nghiêm trọng. AI Bot đã ngắt phiên lập tức, kích hoạt chặn RLS trên Database và tạm khóa 3 ngày."
            };

            return new ContainmentActionResult(
                detailMessage,
                "NGAT_PHIEN_BAT_RLS_KHOA_3_NGAY",
                RequireRlsRestriction: true);
        }

        // =========================================================================
        // 2. MỨC CAO (Risk: 85% – 92%) -> Khóa 1 ngày (24 giờ)
        // - Spam bình luận/đánh giá: Khóa 1 ngày + Ẩn toàn bộ spam của tài khoản đó
        // - Sai mật khẩu >= 3 lần khung giờ 23h-5h sáng: Khóa 1 ngày + Reset bộ đếm sai
        // - Tái phạm sai mật khẩu >= 3 lần sau khi hết khóa 1 giờ: Khóa 1 ngày + Reset bộ đếm sai
        // =========================================================================
        if (score >= 0.85)
        {
            var lockEnd = DateTimeOffset.UtcNow.AddDays(1);
            await LockAndRevokeSessionInternalAsync(userManager, user, lockEnd);
            EnsureIdentitySucceeded(
                await userManager.ResetAccessFailedCountAsync(user),
                user.Id,
                "reset failed access count");
            await SetUserSecurityClaimInternalAsync(userManager, user, claims, ClaimSecurityStage, StageLocked1Day);
            await SetUserSecurityClaimInternalAsync(
                userManager, user, claims, "ai:security:lockout_reason", analysis.Explanation);

            if (analysis.Kind is "COMMUNICATION_SEVERE_SPAM" or "COMMUNICATION_SPAM")
            {
                var hiddenCount = await HideSpamContentInternalAsync(
                    appDbContext, connection, transaction, user.Id, item.OccurredAt, 1, cancellationToken);
                return new ContainmentActionResult(
                    $"Tài khoản [{displayAccount}] gửi {item.RecentReviewsInOneMinute} bình luận/đánh giá trong 1 phút. Hệ thống đã ẩn {hiddenCount} nội dung trong phút vi phạm, thu hồi phiên và khóa tài khoản 24 giờ.",
                    "NGAT_PHIEN_KHOA_1_NGAY_VA_AN_SPAM",
                    RequireRlsRestriction: false);
            }

            if (analysis.Kind == "OFF_HOURS_ABNORMAL_LOGIN")
            {
                return new ContainmentActionResult(
                    $"Tài khoản [{displayAccount}] nhập sai mật khẩu {Math.Max(failedCount, 3)} lần vào khung giờ khuya (23h–5h sáng). AI Bot đã khóa tài khoản 1 ngày (24 giờ) và báo cho Admin.",
                    "KHOA_1_NGAY_GIO_BAT_THUONG",
                    RequireRlsRestriction: false);
            }

            if (analysis.Kind == "REPEATED_FAILED_LOGIN")
            {
                return new ContainmentActionResult(
                    $"Tài khoản [{displayAccount}] tái phạm nhập sai mật khẩu {Math.Max(failedCount, 3)} lần sau khi đã hết hạn khóa 1 giờ trước đó. AI Bot đã khóa tài khoản 1 ngày (24 giờ).",
                    "KHOA_1_NGAY_TAI_PHAM_DANG_NHAP",
                    RequireRlsRestriction: false);
            }

            return new ContainmentActionResult(
                $"Tài khoản [{displayAccount}] có rủi ro mức Cao (85%–92%). AI Bot đã khóa tài khoản 1 ngày (24 giờ).",
                "KHOA_TRUNG_BINH_1_NGAY",
                RequireRlsRestriction: false);
        }

        // =========================================================================
        // 3. MỨC TRUNG BÌNH (Risk: 75% – 84%) -> Khóa ngắn 1 giờ
        // - Giờ hành chính nhập sai mật khẩu >= 5 lần -> Khóa 1 giờ + Lưu lịch sử khóa 1h
        // =========================================================================
        if (score >= 0.75)
        {
            var oneHourLockEnd = DateTimeOffset.UtcNow.AddHours(1);
            await LockAndRevokeSessionInternalAsync(userManager, user, oneHourLockEnd);
            EnsureIdentitySucceeded(
                await userManager.ResetAccessFailedCountAsync(user),
                user.Id,
                "reset failed access count");
            await SetUserSecurityClaimInternalAsync(userManager, user, claims, ClaimSecurityStage, StageLocked1Hour);
            await SetUserSecurityClaimInternalAsync(userManager, user, claims, ClaimLockoutHistoryEnd, oneHourLockEnd.ToString("O"));
                await SetUserSecurityClaimInternalAsync(
                    userManager, user, claims, "ai:security:lockout_reason", analysis.Explanation);

            if (analysis.Kind == "BRUTE_FORCE_LOGIN")
            {
                return new ContainmentActionResult(
                    $"Tài khoản [{displayAccount}] nhập sai mật khẩu {Math.Max(failedCount, 5)} lần liên tiếp trong giờ hành chính. AI Bot đã khóa tài khoản 1 giờ (nếu sau khi hết 1 giờ vẫn tái phạm sai 3 lần sẽ bị khóa 1 ngày).",
                    "KHOA_NGAN_1_GIO",
                    RequireRlsRestriction: false);
            }

            return new ContainmentActionResult(
                $"Tài khoản [{displayAccount}] có rủi ro mức Trung bình (75%–84%). AI Bot đã tạm khóa ngắn 1 giờ để bảo vệ tài khoản.",
                "KHOA_NGAN_1_GIO",
                RequireRlsRestriction: false);
        }

        // =========================================================================
        // 4. MỨC THẤP / CẢNH BÁO (Risk: 65% – 74%) -> Không khóa, gửi cảnh báo về Admin
        // =========================================================================
        return new ContainmentActionResult(
            $"Tài khoản [{displayAccount}] có dấu hiệu bất thường ở mức Cảnh báo (65%–74%). Không khóa tài khoản; đã gửi thông báo về trang Security của Admin.",
            "KHONG_KHOA_TANG_GIAM_SAT",
            RequireRlsRestriction: false);
    }

    private static string GetSeverity(double finalScore) => finalScore switch
    {
        >= 0.93 => "NGHIEM_TRONG",
        >= 0.85 => "CAO",
        >= 0.75 => "TRUNG_BINH",
        _ => "THAP"
    };

    internal static async Task<HashSet<string>> GetProtectedAdminIdentifiersInternalAsync(UserManager<ApplicationUser> userManager)
    {
        var identifiers = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            SpecialAdminEmail,
            "admin"
        };

        var specialAdmin = await userManager.FindByEmailAsync(SpecialAdminEmail)
                           ?? await userManager.FindByNameAsync(SpecialAdminEmail);
        if (specialAdmin is not null)
        {
            identifiers.Add(specialAdmin.Id);
            if (!string.IsNullOrWhiteSpace(specialAdmin.Email)) identifiers.Add(specialAdmin.Email);
            if (!string.IsNullOrWhiteSpace(specialAdmin.UserName)) identifiers.Add(specialAdmin.UserName);
        }

        var adminsInRole = await userManager.GetUsersInRoleAsync("Admin");
        foreach (var admin in adminsInRole)
        {
            identifiers.Add(admin.Id);
            if (!string.IsNullOrWhiteSpace(admin.Email)) identifiers.Add(admin.Email);
            if (!string.IsNullOrWhiteSpace(admin.UserName)) identifiers.Add(admin.UserName);
        }

        return identifiers;
    }

    private static async Task CleanupAdminRecordsAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction? transaction,
        string[] adminIds,
        CancellationToken cancellationToken)
    {
        if (adminIds.Length == 0) return;

        await using (var deleteAlerts = new NpgsqlCommand("""
            DELETE FROM ai."SecurityAlerts"
            WHERE "UserId" = ANY(@adminIds);
            """, connection, transaction))
        {
            deleteAlerts.Parameters.AddWithValue("adminIds", NpgsqlDbType.Array | NpgsqlDbType.Text, adminIds);
            await deleteAlerts.ExecuteNonQueryAsync(cancellationToken);
        }

        await using (var skipEvents = new NpgsqlCommand("""
            UPDATE ai."SecurityEvents"
            SET "ProcessingStatus" = 'PROCESSED',
                "ProcessedAt" = COALESCE("ProcessedAt", NOW()),
                "AIProcessedAt" = COALESCE("AIProcessedAt", NOW()),
                "LastProcessingError" = NULL
            WHERE "ProcessingStatus" IN ('PENDING', 'ERROR')
              AND "UserId" = ANY(@adminIds);
            """, connection, transaction))
        {
            skipEvents.Parameters.AddWithValue("adminIds", NpgsqlDbType.Array | NpgsqlDbType.Text, adminIds);
            await skipEvents.ExecuteNonQueryAsync(cancellationToken);
        }
    }

    private static async Task MarkEventProcessedAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        long eventId,
        double modelScore,
        CancellationToken cancellationToken)
    {
        await using var update = new NpgsqlCommand("""
            UPDATE ai."SecurityEvents"
            SET "ProcessingStatus" = 'PROCESSED', "ProcessedAt" = NOW(), "AIProcessedAt" = NOW(),
                "AIModelScore" = @modelScore, "LastProcessingError" = NULL,
                "ProcessingAttempts" = "ProcessingAttempts" + 1
            WHERE "Id" = @id;
            """, connection, transaction);
        update.Parameters.AddWithValue("modelScore", modelScore);
        update.Parameters.AddWithValue("id", eventId);
        await update.ExecuteNonQueryAsync(cancellationToken);
    }

    private static async Task<int> CountRecentReviewsInternalAsync(
        AppDbContext appDbContext,
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        string userId,
        DateTime occurredAtUtc,
        int windowMinutes,
        CancellationToken cancellationToken)
    {
        var localOccurredAt = DateTime.SpecifyKind(occurredAtUtc.ToLocalTime(), DateTimeKind.Unspecified);
        var fromLocal = localOccurredAt.AddMinutes(-windowMinutes);
        if (!appDbContext.Database.IsNpgsql())
        {
            return await appDbContext.Reviews.AsNoTracking()
                .CountAsync(review => review.UserId == userId &&
                                      review.NgayDanhGia >= fromLocal &&
                                      review.NgayDanhGia <= localOccurredAt,
                    cancellationToken);
        }

        await using var command = new NpgsqlCommand("""
            SELECT COUNT(*)
            FROM public."Reviews"
            WHERE "UserId" = @userId
              AND "NgayDanhGia" >= @fromLocal
              AND "NgayDanhGia" <= @untilLocal;
            """, connection, transaction);
        command.Parameters.AddWithValue("userId", userId);
        command.Parameters.Add(new NpgsqlParameter("fromLocal", NpgsqlDbType.Timestamp)
        {
            Value = localOccurredAt.AddMinutes(-windowMinutes)
        });
        command.Parameters.Add(new NpgsqlParameter("untilLocal", NpgsqlDbType.Timestamp)
        {
            Value = localOccurredAt
        });
        return Convert.ToInt32(await command.ExecuteScalarAsync(cancellationToken));
    }

    private static async Task<int> HideSpamContentInternalAsync(
        AppDbContext appDbContext,
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        string userId,
        DateTime occurredAtUtc,
        int windowMinutes,
        CancellationToken cancellationToken)
    {
        var localOccurredAt = DateTime.SpecifyKind(occurredAtUtc.ToLocalTime(), DateTimeKind.Unspecified);
        var fromLocal = localOccurredAt.AddMinutes(-windowMinutes);
        if (!appDbContext.Database.IsNpgsql())
        {
            return await appDbContext.Reviews
                .Where(review => review.UserId == userId &&
                                 review.NgayDanhGia >= fromLocal &&
                                 review.NgayDanhGia <= localOccurredAt &&
                                 !review.IsHidden)
                .ExecuteUpdateAsync(
                    updates => updates.SetProperty(review => review.IsHidden, true),
                    cancellationToken);
        }

        await using var command = new NpgsqlCommand("""
            UPDATE public."Reviews"
            SET "IsHidden" = TRUE
            WHERE "UserId" = @userId
              AND "NgayDanhGia" >= @fromLocal
              AND "NgayDanhGia" <= @untilLocal
              AND "IsHidden" = FALSE;
            """, connection, transaction);
        command.Parameters.AddWithValue("userId", userId);
        command.Parameters.Add(new NpgsqlParameter("fromLocal", NpgsqlDbType.Timestamp) { Value = fromLocal });
        command.Parameters.Add(new NpgsqlParameter("untilLocal", NpgsqlDbType.Timestamp) { Value = localOccurredAt });
        return await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private static bool IsReviewActivity(SecurityEventInput item)
    {
        var activity = $"{item.EventType} {item.Action} {item.RoutePath} {item.TargetObject}";
        return activity.Contains("REVIEW", StringComparison.OrdinalIgnoreCase) ||
               activity.Contains("COMMENT", StringComparison.OrdinalIgnoreCase) ||
               activity.Contains("DANHGIA", StringComparison.OrdinalIgnoreCase) ||
               activity.Contains("BINHLUAN", StringComparison.OrdinalIgnoreCase);
    }

    private static async Task<bool> IsProtectedAdminInternalAsync(UserManager<ApplicationUser> userManager, ApplicationUser user)
    {
        if (string.Equals(user.Email, SpecialAdminEmail, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(user.UserName, SpecialAdminEmail, StringComparison.OrdinalIgnoreCase))
            return true;
        return await userManager.IsInRoleAsync(user, "Admin");
    }

    private static async Task LockAndRevokeSessionInternalAsync(UserManager<ApplicationUser> userManager, ApplicationUser user, DateTimeOffset proposedEnd)
    {
        var lockoutEnd = user.LockoutEnd is { } existingEnd && existingEnd > proposedEnd ? existingEnd : proposedEnd;
        EnsureIdentitySucceeded(await userManager.SetLockoutEnabledAsync(user, true), user.Id, "enable account lockout");
        EnsureIdentitySucceeded(await userManager.SetLockoutEndDateAsync(user, lockoutEnd), user.Id, "set account lockout end");
        EnsureIdentitySucceeded(await userManager.UpdateSecurityStampAsync(user), user.Id, "revoke active sessions");
    }

    private static async Task SetUserSecurityClaimInternalAsync(
        UserManager<ApplicationUser> userManager,
        ApplicationUser user,
        IList<Claim> existingClaims,
        string claimType,
        string claimValue)
    {
        var current = existingClaims.FirstOrDefault(c => c.Type == claimType);
        var newClaim = new Claim(claimType, claimValue);
        if (current is null)
            EnsureIdentitySucceeded(await userManager.AddClaimAsync(user, newClaim), user.Id, $"add claim {claimType}");
        else if (current.Value != claimValue)
            EnsureIdentitySucceeded(await userManager.ReplaceClaimAsync(user, current, newClaim), user.Id, $"replace claim {claimType}");
    }

    private static void EnsureIdentitySucceeded(IdentityResult result, string userId, string operation)
    {
        if (!result.Succeeded)
        {
            var errors = string.Join("; ", result.Errors.Select(error => $"{error.Code}: {error.Description}"));
            throw new InvalidOperationException($"Could not {operation} for account {userId}: {errors}");
        }
    }

    internal static async Task<NativeAiArtifact> TrainInternalAsync(
        IConfiguration configuration,
        NativeAiModelStore models,
        ClaimsPrincipal? principal,
        CancellationToken cancellationToken)
    {
        var samples = new List<(DateTime At, double[] Features)>();
        await using (var connection = await OpenInternalAsync(configuration, principal, cancellationToken))
        await using (var command = new NpgsqlCommand("""
            SELECT *
            FROM ai."SecurityEvents"
            WHERE "IsBaselineEligible" = TRUE AND COALESCE("GroundTruthLabel", 'NORMAL') = 'NORMAL'
              AND "IsOutsideAllowedScope" = FALSE
            ORDER BY "OccurredAt", "Id";
            """, connection))
        await using (var reader = await command.ExecuteReaderAsync(cancellationToken))
        {
            while (await reader.ReadAsync(cancellationToken))
            {
                var item = new SecurityEventInput(reader);
                samples.Add((item.OccurredAt, Features(item)));
            }
        }

        if (samples.Count < 100)
            throw new InvalidOperationException($"Cần tối thiểu 100 sự kiện bình thường đã được Admin duyệt; hiện có {samples.Count}.");

        var rows = samples.Select(sample => sample.Features).ToArray();
        var split = Math.Clamp((int)(rows.Length * 0.8), 1, rows.Length - 1);
        var center = ColumnQuantile(rows.Take(split).ToArray(), 0.5);
        var scale = InterquartileScale(rows.Take(split).ToArray());
        var normalized = rows.Select(row => Normalize(row, center, scale)).ToArray();

        var network = NativeDenseNetwork.Create([48, 32, 16, 8, 16, 32, 48], 20261023);
        var trainingLoss = network.Train(
            normalized.Take(split).ToArray(),
            normalized.Take(split).ToArray(),
            epochs: 35,
            learningRate: 0.0015,
            maxRows: 1800,
            cancellationToken);

        var errors = normalized.Skip(split).Select(row => Mse(network.Predict(row), row)).Order().ToArray();
        var validationLoss = errors.Average();
        var threshold = Math.Max(Quantile(errors, 0.99), 1e-8);

        var artifact = new NativeAiArtifact
        {
            ModelName = ModelName,
            ModelVersion = ModelVersion,
            TrainedAtUtc = DateTime.UtcNow,
            TrainingRows = split,
            Threshold = threshold,
            ValidationLoss = validationLoss,
            Center = center,
            Scale = scale,
            Network = network,
            Metrics = new Dictionary<string, object?> { ["training_mse"] = trainingLoss, ["validation_mse"] = validationLoss, ["threshold_quantile"] = 0.99 }
        };

        await models.SaveAsync(ArtifactFile, artifact, cancellationToken);
        await RegisterModelInternalAsync(configuration, models, principal, artifact, "SECURITY", cancellationToken);
        return artifact;
    }

    private static async Task RegisterModelInternalAsync(
        IConfiguration configuration,
        NativeAiModelStore models,
        ClaimsPrincipal? principal,
        NativeAiArtifact artifact,
        string task,
        CancellationToken cancellationToken)
    {
        var uri = models.ArtifactUri(ArtifactFile);
        var sha = NativeAiModelStore.Sha256(uri);
        await using var connection = await OpenInternalAsync(configuration, principal, cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        await using (var deactivate = new NpgsqlCommand(
            "UPDATE ai.\"ModelRegistry\" SET \"IsActive\" = FALSE WHERE \"ModelName\" = @name;", connection, transaction))
        {
            deactivate.Parameters.AddWithValue("name", ModelName);
            await deactivate.ExecuteNonQueryAsync(cancellationToken);
        }

        await using var command = new NpgsqlCommand("""
            INSERT INTO ai."ModelRegistry"
                ("ModelName", "ModelVersion", "TaskName", "ArtifactUri", "ArtifactSha256", "IsActive", "Metrics")
            VALUES (@name, @version, @task, @uri, @sha, TRUE, CAST(@metrics AS jsonb))
            ON CONFLICT ("ModelName", "ModelVersion") DO UPDATE SET
                "ArtifactUri" = EXCLUDED."ArtifactUri", "ArtifactSha256" = EXCLUDED."ArtifactSha256",
                "IsActive" = TRUE, "Metrics" = EXCLUDED."Metrics";
            """, connection, transaction);

        command.Parameters.AddWithValue("name", ModelName);
        command.Parameters.AddWithValue("version", ModelVersion);
        command.Parameters.AddWithValue("task", task);
        command.Parameters.AddWithValue("uri", uri);
        command.Parameters.AddWithValue("sha", sha);
        command.Parameters.AddWithValue("metrics", JsonSerializer.Serialize(artifact.Metrics));
        await command.ExecuteNonQueryAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    private static double[] Features(SecurityEventInput item)
    {
        var localTime = item.OccurredAt.ToLocalTime();
        var hour = localTime.Hour + localTime.Minute / 60d;
        var weekday = (int)localTime.DayOfWeek;
        var action = $"{item.EventType} {item.Action}".ToUpperInvariant();
        var failedLogin = !item.Success && new[] { "LOGIN", "SIGNIN", "AUTH", "PASSWORD" }.Any(action.Contains);

        var result = new List<double>
        {
            Math.Sin(2 * Math.PI * hour / 24), Math.Cos(2 * Math.PI * hour / 24),
            Math.Sin(2 * Math.PI * weekday / 7), Math.Cos(2 * Math.PI * weekday / 7),
            Math.Log(1 + Math.Max(0, item.RowsReturned)), Math.Log(1 + Math.Max(0, item.ResponseBytes)),
            Math.Log(1 + Math.Max(0, item.RequestsPerMinute)), Math.Log(1 + Math.Max(0, item.FailedLogins)),
            Math.Log(1 + Math.Max(0, item.DistinctRoutes)), Math.Log(1 + Math.Max(0, item.AccessDenied)),
            item.Privileged ? 1 : 0, item.OffHours ? 1 : 0,
            item.StatusCode is >= 200 and < 300 ? 1 : 0,
            item.StatusCode is >= 400 and < 500 ? 1 : 0,
            item.StatusCode >= 500 ? 1 : 0, failedLogin ? 1 : 0
        };
        result.AddRange(HashVector(item.EventType));
        result.AddRange(HashVector(item.RoutePath ?? item.TargetObject ?? "UNKNOWN"));
        return result.ToArray();
    }

    private static double[] HashVector(string? value)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes((value ?? "UNKNOWN").ToUpperInvariant()));
        var result = new double[16];
        var index = bytes[0] % result.Length;
        result[index] = (bytes[1] & 1) == 0 ? -1 : 1;
        return result;
    }

    internal static async Task<NpgsqlConnection> OpenInternalAsync(
        IConfiguration configuration,
        ClaimsPrincipal? principal,
        CancellationToken cancellationToken)
    {
        var connection = new NpgsqlConnection(PostgresConnectionFactory.ResolveNpgsqlConnectionString(configuration));
        await connection.OpenAsync(cancellationToken);
        try
        {
            var effectiveUser = principal ?? CreateBackgroundAdminPrincipal();
            await PostgresRlsContext.ApplyAsync(connection, effectiveUser, cancellationToken);
        }
        catch
        {
            await connection.DisposeAsync();
            throw;
        }
        return connection;
    }

    internal static ClaimsPrincipal CreateBackgroundAdminPrincipal()
    {
        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, SpecialAdminEmail),
            new Claim(ClaimTypes.Name, SpecialAdminEmail),
            new Claim(ClaimTypes.Email, SpecialAdminEmail),
            new Claim(ClaimTypes.Role, "Admin")
        };
        return new ClaimsPrincipal(new ClaimsIdentity(claims, "AiBackgroundWorker"));
    }

    internal static bool IsDatabaseError(Exception exception) =>
        exception is NpgsqlException or InvalidOperationException or ArgumentException;

    private static double[] Normalize(double[] row, double[] center, double[] scale) =>
        row.Select((value, index) => Math.Clamp((value - center[index]) / Math.Max(scale[index], 1e-8), -8, 8)).ToArray();

    private static double Mse(double[] left, double[] right) =>
        left.Select((value, index) => (value - right[index]) * (value - right[index])).Average();

    private static bool HasTable(string? target, string table) => target?
        .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
        .Any(candidate => candidate.Equals(table, StringComparison.OrdinalIgnoreCase)) == true;

    private static double[] ColumnQuantile(double[][] rows, double quantile) =>
        Enumerable.Range(0, rows[0].Length).Select(column => Quantile(rows.Select(row => row[column]).Order().ToArray(), quantile)).ToArray();

    private static double[] InterquartileScale(double[][] rows)
    {
        var q25 = ColumnQuantile(rows, 0.25);
        var q75 = ColumnQuantile(rows, 0.75);
        return q25.Select((value, i) => q75[i] - value < 1e-4 ? 1 : q75[i] - value).ToArray();
    }

    private static double Quantile(double[] sorted, double q)
    {
        if (sorted.Length == 0) return 0;
        var index = (sorted.Length - 1) * Math.Clamp(q, 0, 1);
        var lo = (int)Math.Floor(index);
        var hi = (int)Math.Ceiling(index);
        return sorted[lo] + (sorted[hi] - sorted[lo]) * (index - lo);
    }

    private sealed record ThreatAnalysisResult(string Kind, string Category, double RiskScore, string Explanation);

    private sealed record ContainmentActionResult(string AdminMessage, string BotActionSummary, bool RequireRlsRestriction, bool IsAdminSkipped = false);

    private sealed class SecurityEventInput
    {
        public long Id { get; }
        public string? UserId { get; }
        public string EventType { get; }
        public string? Action { get; }
        public string? TargetObject { get; }
        public DateTime OccurredAt { get; }
        public string? RoutePath { get; }
        public int StatusCode { get; }
        public long RowsReturned { get; }
        public long ResponseBytes { get; }
        public bool Success { get; }
        public int RequestsPerMinute { get; }
        public int FailedLogins { get; }
        public int DistinctRoutes { get; }
        public int AccessDenied { get; }
        public bool Privileged { get; }
        public bool OffHours { get; }
        public bool OutsideScope { get; }
        public bool IsSuspicious { get; set; }
        public bool NlpIsSpam { get; }
        public double? NlpSpamScore { get; }
        public int RecentReviewsInOneMinute { get; set; }
        public string ExtraTextPayload { get; }

        public SecurityEventInput(NpgsqlDataReader reader)
        {
            Id = Convert.ToInt64(reader["Id"]);
            UserId = reader["UserId"] is DBNull ? null : reader["UserId"]?.ToString();
            EventType = reader["EventType"]?.ToString() ?? "UNKNOWN";
            Action = reader["Action"] is DBNull ? null : reader["Action"]?.ToString();
            TargetObject = reader["TargetObject"] is DBNull ? null : reader["TargetObject"]?.ToString();
            OccurredAt = DateTime.SpecifyKind(Convert.ToDateTime(reader["OccurredAt"]), DateTimeKind.Utc);
            RoutePath = reader["RoutePath"] is DBNull ? null : reader["RoutePath"]?.ToString();
            StatusCode = reader["StatusCode"] is DBNull ? 0 : Convert.ToInt32(reader["StatusCode"]);
            RowsReturned = reader["RowsReturned"] is DBNull ? 0L : Convert.ToInt64(reader["RowsReturned"]);
            ResponseBytes = reader["ResponseBytes"] is DBNull ? 0L : Convert.ToInt64(reader["ResponseBytes"]);
            Success = reader["Success"] is not DBNull && Convert.ToBoolean(reader["Success"]);
            RequestsPerMinute = reader["RequestCount1m"] is DBNull ? 0 : Convert.ToInt32(reader["RequestCount1m"]);
            FailedLogins = reader["FailedLoginCount5m"] is DBNull ? 0 : Convert.ToInt32(reader["FailedLoginCount5m"]);
            DistinctRoutes = reader["DistinctRoutes10m"] is DBNull ? 0 : Convert.ToInt32(reader["DistinctRoutes10m"]);
            AccessDenied = reader["AccessDeniedCount5m"] is DBNull ? 0 : Convert.ToInt32(reader["AccessDeniedCount5m"]);
            Privileged = reader["IsPrivilegedAction"] is not DBNull && Convert.ToBoolean(reader["IsPrivilegedAction"]);

            var localHour = OccurredAt.ToLocalTime().Hour;
            var dbOffHours = reader["IsOffHours"] is not DBNull && Convert.ToBoolean(reader["IsOffHours"]);
            OffHours = dbOffHours || localHour >= 23 || localHour < 5;
            OutsideScope = reader["IsOutsideAllowedScope"] is not DBNull && Convert.ToBoolean(reader["IsOutsideAllowedScope"]);
            var metadataText = reader["Metadata"] is DBNull ? "{}" : reader["Metadata"]?.ToString() ?? "{}";
            using var metadata = JsonDocument.Parse(metadataText);
            if (metadata.RootElement.ValueKind == JsonValueKind.Object)
            {
                var root = metadata.RootElement;
                var spamFlag = ReadBoolean(root, "nlp_is_spam") || ReadBoolean(root, "is_spam");
                var spamScore = ReadNumber(root, "nlp_spam_score");
                NlpSpamScore = root.TryGetProperty("nlp_spam_score", out var scoreValue) &&
                               scoreValue.TryGetDouble(out var parsedScore)
                    ? Math.Clamp(parsedScore, 0, 1)
                    : null;
                NlpIsSpam = spamFlag || spamScore >= 0.8;
                IsSuspicious = ReadBoolean(root, "is_suspicious") ||
                               ReadNumber(root, "rapid_login_requests_1m") >= 5 ||
                               ReadNumber(root, "distinct_ip_count_24h") >= 3;
            }

            // Thu thập toàn bộ chuỗi từ các cột phụ (như Metadata, Details, Username, Email, RequestBody...) nếu có
            var extraBuilder = new StringBuilder();
            for (var i = 0; i < reader.FieldCount; i++)
            {
                if (!reader.IsDBNull(i))
                {
                    var val = reader.GetValue(i)?.ToString();
                    if (!string.IsNullOrWhiteSpace(val) && val.Contains('@'))
                    {
                        extraBuilder.Append(' ').Append(val);
                    }
                }
            }
            ExtraTextPayload = extraBuilder.ToString();
        }

        private static bool ReadBoolean(JsonElement root, string propertyName) =>
            root.TryGetProperty(propertyName, out var value) && value.ValueKind == JsonValueKind.True;

        private static double ReadNumber(JsonElement root, string propertyName) =>
            root.TryGetProperty(propertyName, out var value) && value.TryGetDouble(out var number)
                ? number
                : 0;
    }
}

/// <summary>
/// Worker quét và xử lý sự kiện mỗi 5 giây khi ASP.NET Core host đang chạy;
/// kiểm tra cập nhật mô hình định kỳ mà không cần Admin mở trang web.
/// </summary>
public sealed class SecurityAiBackgroundService : BackgroundService
{
    private static readonly TimeSpan ScanInterval = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan TrainCheckInterval = TimeSpan.FromHours(6);

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<SecurityAiBackgroundService> _logger;
    private DateTime _lastTrainCheckUtc = DateTime.MinValue;

    public SecurityAiBackgroundService(
        IServiceScopeFactory scopeFactory,
        ILogger<SecurityAiBackgroundService> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await Task.Delay(TimeSpan.FromSeconds(3), stoppingToken);
        _logger.LogInformation("Security AI background worker started; it scans every {IntervalSeconds} seconds while the host is running.",
            ScanInterval.TotalSeconds);

        using var timer = new PeriodicTimer(ScanInterval);
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await using var scope = _scopeFactory.CreateAsyncScope();
                var configuration = scope.ServiceProvider.GetRequiredService<IConfiguration>();
                var models = scope.ServiceProvider.GetRequiredService<NativeAiModelStore>();
                var appDbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
                var systemPrincipal = SecurityController.CreateBackgroundAdminPrincipal();

                if (DateTime.UtcNow - _lastTrainCheckUtc >= TrainCheckInterval)
                {
                    _lastTrainCheckUtc = DateTime.UtcNow;
                    await SecurityController.EnsureModelTrainedInternalAsync(
                        configuration,
                        models,
                        systemPrincipal,
                        stoppingToken);
                }

                var processedCount = await SecurityController.ProcessBatchInternalAsync(
                    configuration,
                    models,
                    appDbContext,
                    userManager,
                    _logger,
                    systemPrincipal,
                    stoppingToken);

                if (processedCount > 0)
                {
                    _logger.LogInformation("AI Background Worker đã tự động phân tích và xử lý {Count} sự kiện bảo mật.", processedCount);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Lỗi tạm thời trong chu kỳ quét tự động của SecurityAiBackgroundService.");
            }

            await timer.WaitForNextTickAsync(stoppingToken);
        }
    }
}