using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Net;
using System.Security.Claims;
using BaiCuoiKy.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using NpgsqlTypes;

namespace BaiCuoiKy.Services;

public sealed class SecurityAnomalyDetector
{
    private readonly AppDbContext _db;
    private readonly ILogger<SecurityAnomalyDetector> _logger;
    private readonly DeepBehaviorModel _deepModel;
    private readonly IConfiguration _configuration;
    private readonly UserManager<ApplicationUser> _userManager;

    public SecurityAnomalyDetector(AppDbContext db, ILogger<SecurityAnomalyDetector> logger,
        DeepBehaviorModel deepModel, IConfiguration configuration, UserManager<ApplicationUser> userManager)
    {
        _db = db;
        _logger = logger;
        _deepModel = deepModel;
        _configuration = configuration;
        _userManager = userManager;
    }

    public static string HashAccount(string? account)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes((account ?? "unknown").Trim().ToUpperInvariant()));
        return Convert.ToHexString(bytes);
    }

    public static string MaskAccount(string? account)
    {
        if (string.IsNullOrWhiteSpace(account)) return "không rõ";
        var value = account.Trim();
        var at = value.IndexOf('@');
        return at > 1 ? value[..2] + "***" + value[at..] : value[..Math.Min(2, value.Length)] + "***";
    }

    public async Task RecordLoginAsync(string? account, string ip, bool succeeded, string? path = null,
        bool alreadyLockedOut = false)
    {
        var now = DateTime.UtcNow;
        var accountKey = HashAccount(account);
        var identityUser = string.IsNullOrWhiteSpace(account)
            ? null
            : await _userManager.FindByNameAsync(account) ?? await _userManager.FindByEmailAsync(account);
        var type = succeeded ? "LoginSuccess" : alreadyLockedOut ? "LoginBlocked" : "LoginFailure";
        var severity = "Info";
        var detail = succeeded
            ? "Đăng nhập thành công"
            : alreadyLockedOut
                ? "Từ chối đăng nhập vì tài khoản đang trong thời gian khóa."
                : "Đăng nhập thất bại";

        var recentAccountEvents = await _db.SecurityEvents.AsNoTracking()
            .Where(e => e.AccountKey == accountKey &&
                (e.EventType == "LoginFailure" || e.EventType == "BruteForce" || e.EventType == "LoginSuccess") &&
                e.OccurredAtUtc >= now.AddHours(-1))
            .OrderByDescending(e => e.OccurredAtUtc)
            .Select(e => e.EventType)
            .Take(500)
            .ToListAsync();

        var accountFailures = 0;
        foreach (var eventType in recentAccountEvents)
        {
            if (eventType == "LoginSuccess")
                break;

            if (eventType is "LoginFailure" or "BruteForce")
                accountFailures++;
        }

        var failures = accountFailures + (!succeeded && !alreadyLockedOut ? 1 : 0);
        var previousIp = await _db.SecurityEvents.AsNoTracking()
            .Where(e => e.EventType == "LoginSuccess" && e.AccountKey == accountKey)
            .OrderByDescending(e => e.OccurredAtUtc).Select(e => e.IpAddress).FirstOrDefaultAsync();
        var isNewIp = previousIp != null && previousIp != ip;
        var recentLogins = await _db.SecurityEvents.CountAsync(e => e.EventType == "LoginSuccess" &&
            e.AccountKey == accountKey && e.OccurredAtUtc >= now.AddHours(-24));
        var distinctIps = await _db.SecurityEvents.AsNoTracking().Where(e => e.EventType == "LoginSuccess" &&
            e.AccountKey == accountKey && e.OccurredAtUtc >= now.AddHours(-24)).Select(e => e.IpAddress).Distinct().CountAsync();
        var rapidLoginRequests = await _db.SecurityEvents.CountAsync(e =>
            e.AccountKey == accountKey &&
            (e.EventType == "LoginFailure" || e.EventType == "BruteForce" ||
             e.EventType == "LoginSuccess" || e.EventType == "LoginBlocked") &&
            e.OccurredAtUtc >= now.AddMinutes(-1)) + 1;
        var localHour = now.AddHours(7).Hour;
        var features = new[] { localHour / 23f, Math.Min(failures, 10) / 10f, isNewIp ? 1f : 0f,
            Math.Min(recentLogins, 20) / 20f, Math.Min(distinctIps, 10) / 10f };

        if (!_deepModel.IsReady)
        {
            var history = await _db.SecurityEvents.AsNoTracking().Where(e => e.EventType == "LoginSuccess" &&
                    e.LoginHourLocal != null && e.RecentFailures != null && e.NewIp != null && e.RecentLogins != null && e.DistinctIps != null)
                .OrderByDescending(e => e.OccurredAtUtc).Take(500)
                .Select(e => new { e.LoginHourLocal, e.RecentFailures, e.NewIp, e.RecentLogins, e.DistinctIps })
                .ToListAsync();
            _deepModel.WarmUp(history.AsEnumerable().Reverse().Select(e => new[]
            {
                e.LoginHourLocal!.Value / 23f, Math.Min(e.RecentFailures!.Value, 10) / 10f,
                e.NewIp!.Value ? 1f : 0f, Math.Min(e.RecentLogins!.Value, 20) / 20f,
                Math.Min(e.DistinctIps!.Value, 10) / 10f
            }));
        }

        var anomalyScore = _deepModel.Score(features);
        var isSuspicious = anomalyScore >= 0.12f || rapidLoginRequests >= 5 ||
                           distinctIps >= 3 || (isNewIp && recentLogins >= 3);
        var offHours = localHour < 5 || localHour >= 23;
        var loginAlertKind = (string?)null;
        var hasRecentOneHourLockout = false;
        if (identityUser is not null)
        {
            var userClaims = await _userManager.GetClaimsAsync(identityUser);
            var previousOneHourLockout = userClaims
                .FirstOrDefault(claim => claim.Type == "ai:security:last_1h_lockout_end")?.Value;
            hasRecentOneHourLockout =
                DateTimeOffset.TryParse(previousOneHourLockout, out var previousEnd) &&
                previousEnd <= DateTimeOffset.UtcNow &&
                previousEnd > DateTimeOffset.UtcNow.AddDays(-7);
        }

        if (!succeeded && !alreadyLockedOut)
        {
            if ((!offHours && failures >= 5) ||
                (offHours && failures >= 3 && isSuspicious) ||
                (!offHours && hasRecentOneHourLockout && failures >= 3))
            {
                type = "BruteForce";
                var shouldLockForOneDay = (offHours && failures >= 3 && isSuspicious) ||
                    (!offHours && hasRecentOneHourLockout && failures >= 3);
                loginAlertKind = offHours && shouldLockForOneDay
                    ? "OFF_HOURS_ABNORMAL_LOGIN"
                    : shouldLockForOneDay
                        ? "REPEATED_FAILED_LOGIN"
                        : "BRUTE_FORCE_LOGIN";
                severity = shouldLockForOneDay ? "High" : "Medium";
                detail = $"Có {failures} lần đăng nhập sai liên tiếp trong 1 giờ; AI {(isSuspicious ? "xác nhận hành vi đáng ngờ" : "không ghi nhận bất thường bổ sung")}.";
            }
        }
        else if (succeeded)
        {
            if (isNewIp)
            {
                type = "NewLoginIp";
                severity = "Medium";
                detail = "Tài khoản đăng nhập từ địa chỉ IP chưa thấy trong lần đăng nhập trước.";
            }
            if (localHour < 5 || localHour >= 23)
            {
                type = "UnusualLoginTime";
                severity = severity == "Medium" ? "High" : "Medium";
                detail += " Thời điểm đăng nhập nằm ngoài khung giờ 05:00–23:00 (giờ Việt Nam).";
            }
        }

        if (anomalyScore >= 0.12f)
        {
            if (succeeded) type = "DeepAnomaly";
            if (loginAlertKind is null && severity is ("Info" or "Medium")) severity = "High";
            detail += $" Autoencoder học sâu đánh giá hành vi khác hồ sơ: {anomalyScore:P1}.";
        }

        long? aiEventId = null;
        Exception? logFailure = null;
        try
        {
            aiEventId = await SaveAsync(new SecurityEvent
            {
                EventType = type,
                AccountKey = accountKey,
                AccountLabel = MaskAccount(account),
                IpAddress = ip,
                Detail = detail,
                RequestPath = path,
                Severity = severity,
                OccurredAtUtc = now,
                LoginHourLocal = localHour,
                RecentFailures = failures,
                NewIp = isNewIp,
                RecentLogins = recentLogins,
                DistinctIps = distinctIps,
                AnomalyScore = anomalyScore
            }, identityUser?.Id, isSuspicious, rapidLoginRequests,
                identityUser?.Email ?? identityUser?.UserName ?? account?.Trim(), loginAlertKind);
        }
        catch (Exception exception) when (
            exception is DbUpdateException or InvalidOperationException or NpgsqlException or ArgumentException)
        {
            logFailure = exception;
        }

        if (!succeeded && !alreadyLockedOut && identityUser is not null &&
            !await _userManager.IsInRoleAsync(identityUser, "Admin"))
        {
            TimeSpan? lockDuration = null;
            string? stage = null;
            string? lockReason = null;

            if (offHours && failures >= 3 && isSuspicious)
            {
                lockDuration = TimeSpan.FromDays(1);
                stage = "LOCKED_1_DAY";
                lockReason = "Phát hiện 3 lần đăng nhập sai trong khung giờ đêm kèm hành vi bất thường; tài khoản bị khóa 24 giờ.";
            }
            else if (!offHours && hasRecentOneHourLockout && failures >= 3)
            {
                lockDuration = TimeSpan.FromDays(1);
                stage = "LOCKED_1_DAY";
                lockReason = "Tài khoản tái phạm sau lần khóa 1 giờ; tài khoản bị khóa 24 giờ.";
            }
            else if (!offHours && failures >= 5)
            {
                lockDuration = TimeSpan.FromHours(1);
                stage = "LOCKED_1_HOUR";
                lockReason = "Đăng nhập sai 5 lần liên tiếp trong 1 giờ; tài khoản bị khóa 1 giờ.";
            }

            if (lockDuration.HasValue && stage is not null && lockReason is not null)
            {
                var lockoutEnd = await ApplyLockoutAsync(
                    identityUser, DateTimeOffset.UtcNow.Add(lockDuration.Value), stage, lockReason);

                if (stage == "LOCKED_1_HOUR")
                    await SetUserClaimAsync(identityUser, "ai:security:last_1h_lockout_end", lockoutEnd.ToString("O"));

                if (aiEventId.HasValue)
                    await UpdateAutomaticActionNoteAsync(aiEventId.Value,
                        $"{lockReason} Mọi phiên đăng nhập hiện có đã bị thu hồi.");
            }
        }

        if (succeeded)
        {
            if (identityUser is not null)
                await ClearLockoutHistoryOnSuccessAsync(identityUser);

            if (anomalyScore == null || anomalyScore < 0.12f)
                _deepModel.LearnNormal(features);
        }

        if (logFailure is not null && !succeeded)
            throw new InvalidOperationException("Không thể lưu nhật ký đăng nhập; chính sách khóa vẫn đã được kiểm tra.", logFailure);
    }

    private async Task<DateTimeOffset> ApplyLockoutAsync(
        ApplicationUser user,
        DateTimeOffset proposedEnd,
        string stage,
        string reason)
    {
        var lockoutEnd = user.LockoutEnd is { } existingEnd && existingEnd > proposedEnd
            ? existingEnd
            : proposedEnd;
        var lockoutEnabled = await _userManager.SetLockoutEnabledAsync(user, true);
        EnsureIdentitySucceeded(lockoutEnabled, user.Id, "enable account lockout");

        var lockoutResult = await _userManager.SetLockoutEndDateAsync(user, lockoutEnd);
        EnsureIdentitySucceeded(lockoutResult, user.Id, "set account lockout end");

        var resetResult = await _userManager.ResetAccessFailedCountAsync(user);
        EnsureIdentitySucceeded(resetResult, user.Id, "reset failed access count");

        await SetUserClaimAsync(user, "ai:security:stage", stage);
        await SetUserClaimAsync(user, "ai:security:lockout_reason", reason);

        var stampResult = await _userManager.UpdateSecurityStampAsync(user);
        EnsureIdentitySucceeded(stampResult, user.Id, "revoke active sessions");
        return lockoutEnd;
    }

    private async Task SetUserClaimAsync(ApplicationUser user, string claimType, string claimValue)
    {
        var current = (await _userManager.GetClaimsAsync(user))
            .FirstOrDefault(claim => claim.Type == claimType);
        var result = current is null
            ? await _userManager.AddClaimAsync(user, new Claim(claimType, claimValue))
            : current.Value == claimValue
                ? IdentityResult.Success
                : await _userManager.ReplaceClaimAsync(user, current, new Claim(claimType, claimValue));
        EnsureIdentitySucceeded(result, user.Id, $"update security claim {claimType}");
    }

    private async Task ClearLockoutHistoryOnSuccessAsync(ApplicationUser user)
    {
        var claims = await _userManager.GetClaimsAsync(user);
        var lockoutClaims = claims.Where(claim =>
            claim.Type is "ai:security:stage" or "ai:security:last_1h_lockout_end" or
                "ai:security:lockout_reason").ToArray();
        if (lockoutClaims.Length == 0)
            return;

        EnsureIdentitySucceeded(
            await _userManager.RemoveClaimsAsync(user, lockoutClaims),
            user.Id,
            "clear expired lockout history after successful login");
    }

    private void EnsureIdentitySucceeded(IdentityResult result, string userId, string operation)
    {
        if (result.Succeeded)
            return;

        var errors = string.Join("; ", result.Errors.Select(error => $"{error.Code}: {error.Description}"));
        _logger.LogError("Identity could not {Operation} for account {UserId}: {Errors}", operation, userId, errors);
        throw new InvalidOperationException($"Không thể {operation} cho tài khoản {userId}: {errors}");
    }

    public async Task RecordSuspiciousRequestAsync(string ip, string path, string signal)
    {
        var now = DateTime.UtcNow;
        var recent = await _db.SecurityEvents.CountAsync(e => e.EventType == "SuspiciousRequest" &&
            e.IpAddress == ip && e.OccurredAtUtc >= now.AddMinutes(-10));
        await SaveAsync(new SecurityEvent
        {
            EventType = "SuspiciousRequest",
            IpAddress = ip,
            RequestPath = path.Length > 400 ? path[..400] : path,
            Detail = signal,
            Severity = recent >= 4 ? "Critical" : recent >= 1 ? "High" : "Medium",
            OccurredAtUtc = now
        });
    }

    /// <summary>
    /// Records a lightweight request summary in PostgreSQL and immediately creates an
    /// Admin alert for rate, failed-login and access-denied bursts. Paths only are stored;
    /// query strings and request bodies are deliberately excluded.
    /// </summary>
    public async Task RecordHttpRequestAsync(string? userId, string ip, string path, string method,
        int statusCode, long responseBytes, double durationMs, bool privilegedAction,
        DatabaseQueryAuditSnapshot? databaseAudit = null, CancellationToken cancellationToken = default)
    {
        databaseAudit ??= DatabaseQueryAuditSnapshot.Empty;
        if (path.Length > 500) path = path[..500];
        if (responseBytes < 0) responseBytes = 0;
        var tableNames = JsonSerializer.Serialize(databaseAudit.Tables);
        var queryFingerprints = JsonSerializer.Serialize(databaseAudit.QueryFingerprints);
        var targetObject = databaseAudit.Tables.Count == 0 ? path : string.Join(",", databaseAudit.Tables);
        if (targetObject.Length > 256) targetObject = targetObject[..256];
        try
        {
            var connectionString = PostgresConnectionFactory.ResolveNpgsqlConnectionString(_configuration);
            await using var connection = new NpgsqlConnection(connectionString);
            await connection.OpenAsync(cancellationToken);
            var sourceIp = IPAddress.TryParse(ip, out var parsedIp) ? parsedIp : null;
            var localHour = DateTime.UtcNow.AddHours(7).Hour;
            var offHours = localHour < 5 || localHour >= 23;
            await using var command = new NpgsqlCommand("""
                WITH recent AS (
                    SELECT
                        COUNT(*) FILTER (WHERE "OccurredAt" >= NOW() - INTERVAL '1 minute')::integer AS request_count,
                        COUNT(*) FILTER (WHERE "OccurredAt" >= NOW() - INTERVAL '5 minutes'
                            AND NOT "Success" AND ("Action" LIKE 'LOGIN%' OR "EventType" ILIKE '%LOGIN%'))::integer AS failed_count,
                        (COUNT(DISTINCT "RoutePath") FILTER (WHERE "OccurredAt" >= NOW() - INTERVAL '10 minutes')
                            + CASE WHEN COUNT(*) FILTER (WHERE "OccurredAt" >= NOW() - INTERVAL '10 minutes'
                                AND "RoutePath" = @routePath) = 0 THEN 1 ELSE 0 END)::integer AS distinct_routes,
                        COUNT(*) FILTER (WHERE "OccurredAt" >= NOW() - INTERVAL '5 minutes'
                            AND "StatusCode" IN (401, 403))::integer AS denied_count,
                        COALESCE(SUM(CASE WHEN COALESCE("Metadata"->>'room_query_rows', '') ~ '^[0-9]+$'
                            THEN ("Metadata"->>'room_query_rows')::bigint ELSE 0 END), 0)::bigint AS room_rows,
                        COALESCE(SUM(CASE WHEN COALESCE("Metadata"->>'sensitive_query_rows', '') ~ '^[0-9]+$'
                            THEN ("Metadata"->>'sensitive_query_rows')::bigint ELSE 0 END), 0)::bigint AS sensitive_rows,
                        COALESCE(SUM("RowsReturned"), 0)::bigint AS rows_returned,
                        (SELECT COUNT(*)::integer
                         FROM jsonb_array_elements_text(CAST(@queryFingerprints AS jsonb)) current_fp(value)
                         WHERE NOT EXISTS (
                             SELECT 1
                             FROM ai."SecurityEvents" prior
                             CROSS JOIN LATERAL jsonb_array_elements_text(
                                 CASE WHEN jsonb_typeof(prior."Metadata"->'query_fingerprints') = 'array'
                                      THEN prior."Metadata"->'query_fingerprints' ELSE '[]'::jsonb END
                             ) prior_fp(value)
                             WHERE ((@userId IS NOT NULL AND prior."UserId" = @userId)
                                 OR (@userId IS NULL AND @sourceIp IS NOT NULL AND prior."SourceIp" = @sourceIp))
                               AND prior."OccurredAt" >= NOW() - INTERVAL '30 days'
                               AND prior_fp.value = current_fp.value
                         )) AS novel_query_count
                    FROM ai."SecurityEvents"
                    WHERE "OccurredAt" >= NOW() - INTERVAL '10 minutes'
                      AND ((@sourceIp IS NOT NULL AND "SourceIp" = @sourceIp)
                        OR (@userId IS NOT NULL AND "UserId" = @userId))
                ), event_row AS (
                    INSERT INTO ai."SecurityEvents"
                        ("UserId", "EventType", "Action", "TargetObject", "SourceIp", "RoutePath",
                         "HttpMethod", "StatusCode", "OccurredAt", "RowsReturned", "ResponseBytes", "DurationMs",
                         "Success", "RequestCount1m", "FailedLoginCount5m", "DistinctRoutes10m",
                         "AccessDeniedCount5m", "IsPrivilegedAction", "IsOffHours", "IsOutsideAllowedScope",
                         "IsBaselineEligible", "ProcessingStatus", "ProcessingAttempts", "ProcessedAt",
                         "AIProcessedAt", "AIModelScore", "Metadata")
                    SELECT @userId, CASE WHEN @statusCode IN (401, 403) THEN 'ACCESS_DENIED'
                                        WHEN @rowsReturned > 0 THEN 'DATABASE_READ_ACTIVITY' ELSE 'HTTP_REQUEST' END,
                           @method, @targetObject, @sourceIp, @routePath, @method, @statusCode, NOW(), @rowsReturned,
                           @responseBytes, @durationMs, @statusCode < 400, recent.request_count + 1,
                           recent.failed_count, recent.distinct_routes, recent.denied_count + CASE WHEN @statusCode IN (401, 403) THEN 1 ELSE 0 END,
                           @privileged, @offHours, @statusCode = 403, FALSE, 'PENDING', 0, NULL, NULL, NULL,
                           jsonb_build_object(
                               'source', 'aspnet-ef-query-audit',
                               'query_count', @queryCount,
                               'rows_returned', @rowsReturned,
                               'row_count_is_estimate', TRUE,
                               'room_query_rows', @roomQueryRows,
                               'sensitive_query_rows', @sensitiveQueryRows,
                               'sensitive_query_count', @sensitiveQueryCount,
                               'slow_query_count', @slowQueryCount,
                               'database_duration_ms', @databaseDurationMs,
                               'table_names', CAST(@tableNames AS jsonb),
                               'query_fingerprints', CAST(@queryFingerprints AS jsonb),
                               'room_rows_10m', recent.room_rows + @roomQueryRows,
                               'sensitive_rows_10m', recent.sensitive_rows + @sensitiveQueryRows,
                               'rows_10m', recent.rows_returned + @rowsReturned,
                               'novel_query_count_30d', recent.novel_query_count)
                    FROM recent
                    RETURNING "Id", "UserId", "ResponseBytes", "RequestCount1m", "FailedLoginCount5m", "DistinctRoutes10m",
                              "AccessDeniedCount5m", "IsPrivilegedAction", "IsOffHours", "IsOutsideAllowedScope",
                              "RowsReturned", "TargetObject", "Metadata"
                ), alert_row AS (
                    INSERT INTO ai."SecurityAlerts"
                        ("EventId", "UserId", "LoaiHanhVi", "RiskScore", "NguyenNhanGiaiThich",
                         "YeuCauKichHoatRLS", "TrangThaiXuLy", "MucDoCanhBao", "ModelVersion", "Evidence", "KhuyenNghi")
                    SELECT event_row."Id", event_row."UserId",
                           CASE WHEN event_row."IsOutsideAllowedScope" THEN 'OUT_OF_SCOPE_ACCESS'
                                WHEN event_row."FailedLoginCount5m" >= 5 THEN 'BRUTE_FORCE_LOGIN'
                                WHEN event_row."IsOffHours" AND event_row."IsPrivilegedAction" THEN 'OFF_HOURS_PRIVILEGED_ACCESS'
                                WHEN event_row."Metadata"->>'novel_query_count_30d' ~ '^[0-9]+$'
                                     AND (event_row."Metadata"->>'novel_query_count_30d')::integer >= 3
                                     AND COALESCE((event_row."Metadata"->>'sensitive_query_count')::integer, 0) > 0 THEN 'UNUSUAL_SENSITIVE_QUERY_PATTERN'
                                WHEN COALESCE((event_row."Metadata"->>'sensitive_rows_10m')::bigint, 0) >= 300 THEN 'SENSITIVE_DATA_ACCESS'
                                WHEN COALESCE((event_row."Metadata"->>'room_rows_10m')::bigint, 0) >= 200 THEN 'MASS_ROOM_ACCESS'
                                WHEN event_row."ResponseBytes" >= 10000000 THEN 'MASS_DATA_ACCESS'
                                WHEN event_row."RequestCount1m" >= 60 THEN 'HIGH_REQUEST_RATE'
                                ELSE 'ACCESS_DENIED_BURST' END,
                           CASE WHEN event_row."IsOutsideAllowedScope" THEN 0.98
                                WHEN event_row."FailedLoginCount5m" >= 5 THEN 0.96
                                WHEN event_row."IsOffHours" AND event_row."IsPrivilegedAction" THEN 0.90
                                WHEN COALESCE((event_row."Metadata"->>'sensitive_rows_10m')::bigint, 0) >= 500 THEN 0.98
                                WHEN COALESCE((event_row."Metadata"->>'room_rows_10m')::bigint, 0) >= 500 THEN 0.96
                                WHEN COALESCE((event_row."Metadata"->>'sensitive_rows_10m')::bigint, 0) >= 300 THEN 0.93
                                WHEN COALESCE((event_row."Metadata"->>'room_rows_10m')::bigint, 0) >= 200 THEN 0.92
                                WHEN event_row."Metadata"->>'novel_query_count_30d' ~ '^[0-9]+$'
                                     AND (event_row."Metadata"->>'novel_query_count_30d')::integer >= 3
                                     AND COALESCE((event_row."Metadata"->>'sensitive_query_count')::integer, 0) > 0 THEN 0.82
                                WHEN event_row."ResponseBytes" >= 10000000 THEN 0.90
                                WHEN event_row."RequestCount1m" >= 60 THEN 0.90 ELSE 0.85 END,
                           concat('Request ', @method, ' ', @routePath, '; failed logins=', event_row."FailedLoginCount5m",
                                  ', requests/min=', event_row."RequestCount1m", ', denied/5m=', event_row."AccessDeniedCount5m",
                                  ', rows=', event_row."RowsReturned", ', target=', event_row."TargetObject",
                                  ', new sensitive query shapes=', event_row."Metadata"->>'novel_query_count_30d',
                                  ', status=', @statusCode),
                           FALSE, 'CHUA_XU_LY',
                           CASE WHEN event_row."IsOutsideAllowedScope"
                                      OR COALESCE((event_row."Metadata"->>'sensitive_rows_10m')::bigint, 0) >= 500
                                      OR COALESCE((event_row."Metadata"->>'room_rows_10m')::bigint, 0) >= 500 THEN 'NGHIEM_TRONG'
                                WHEN event_row."FailedLoginCount5m" >= 5 OR event_row."IsOffHours" AND event_row."IsPrivilegedAction"
                                     OR event_row."ResponseBytes" >= 10000000
                                     OR COALESCE((event_row."Metadata"->>'sensitive_rows_10m')::bigint, 0) >= 300
                                     OR COALESCE((event_row."Metadata"->>'room_rows_10m')::bigint, 0) >= 200 THEN 'CAO'
                                ELSE 'TRUNG_BINH' END,
                           'aspnet-request-rules-v1',
                           jsonb_build_object('request_count_1m', event_row."RequestCount1m",
                               'failed_login_count_5m', event_row."FailedLoginCount5m",
                               'distinct_routes_10m', event_row."DistinctRoutes10m",
                               'access_denied_count_5m', event_row."AccessDeniedCount5m",
                               'response_bytes', event_row."ResponseBytes",
                               'rows_returned', event_row."RowsReturned",
                               'target_object', event_row."TargetObject",
                               'query_count', event_row."Metadata"->'query_count',
                               'room_query_rows', event_row."Metadata"->'room_query_rows',
                               'sensitive_query_rows', event_row."Metadata"->'sensitive_query_rows',
                               'room_rows_10m', event_row."Metadata"->'room_rows_10m',
                               'sensitive_rows_10m', event_row."Metadata"->'sensitive_rows_10m',
                               'novel_query_count_30d', event_row."Metadata"->'novel_query_count_30d',
                               'table_names', event_row."Metadata"->'table_names',
                               'query_fingerprints', event_row."Metadata"->'query_fingerprints',
                               'off_hours', event_row."IsOffHours", 'privileged_action', event_row."IsPrivilegedAction",
                               'status_code', @statusCode, 'path', @routePath),
                           'AI tự khóa tạm tài khoản và kết thúc phiên khi đạt ngưỡng; Admin xem thông báo và nhật ký.'
                    FROM event_row
                    WHERE event_row."IsOutsideAllowedScope" OR event_row."FailedLoginCount5m" >= 5
                       OR (event_row."IsOffHours" AND event_row."IsPrivilegedAction")
                       OR event_row."ResponseBytes" >= 10000000
                       OR COALESCE((event_row."Metadata"->>'sensitive_rows_10m')::bigint, 0) >= 150
                       OR COALESCE((event_row."Metadata"->>'room_rows_10m')::bigint, 0) >= 100
                       OR ((event_row."Metadata"->>'novel_query_count_30d') ~ '^[0-9]+$'
                           AND (event_row."Metadata"->>'novel_query_count_30d')::integer >= 3
                           AND COALESCE((event_row."Metadata"->>'sensitive_query_count')::integer, 0) > 0)
                       OR event_row."RequestCount1m" >= 60 OR event_row."AccessDeniedCount5m" >= 10
                    RETURNING "EventId"
                )
                SELECT "Id" FROM event_row;
                """, connection);
            command.Parameters.Add(new NpgsqlParameter("sourceIp", NpgsqlDbType.Inet) { Value = sourceIp is null ? DBNull.Value : sourceIp });
            command.Parameters.Add(new NpgsqlParameter("userId", NpgsqlDbType.Varchar)
            {
                Value = (object?)userId ?? DBNull.Value
            });
            command.Parameters.Add(new NpgsqlParameter("routePath", NpgsqlDbType.Varchar) { Value = path });
            command.Parameters.Add(new NpgsqlParameter("method", NpgsqlDbType.Varchar)
            {
                Value = method.Length > 12 ? method[..12] : method
            });
            command.Parameters.AddWithValue("statusCode", Math.Clamp(statusCode, 100, 599));
            command.Parameters.AddWithValue("responseBytes", responseBytes);
            command.Parameters.AddWithValue("durationMs", Math.Max(0, durationMs));
            command.Parameters.AddWithValue("rowsReturned", databaseAudit.RowsReturned);
            command.Parameters.AddWithValue("roomQueryRows", databaseAudit.RoomQueryRows);
            command.Parameters.AddWithValue("sensitiveQueryRows", databaseAudit.SensitiveQueryRows);
            command.Parameters.AddWithValue("queryCount", databaseAudit.QueryCount);
            command.Parameters.AddWithValue("sensitiveQueryCount", databaseAudit.SensitiveQueryCount);
            command.Parameters.AddWithValue("slowQueryCount", databaseAudit.SlowQueryCount);
            command.Parameters.AddWithValue("databaseDurationMs", Math.Max(0, databaseAudit.DatabaseDurationMs));
            command.Parameters.AddWithValue("tableNames", tableNames);
            command.Parameters.AddWithValue("queryFingerprints", queryFingerprints);
            command.Parameters.AddWithValue("targetObject", targetObject);
            command.Parameters.AddWithValue("privileged", privilegedAction);
            command.Parameters.AddWithValue("offHours", offHours);
            var inserted = await command.ExecuteScalarAsync(cancellationToken);
            if (inserted is long eventId && !string.IsNullOrWhiteSpace(userId))
                await ApplyHttpSecurityResponseAsync(connection, eventId, userId, statusCode, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Do not fail a completed/aborted HTTP request because its telemetry write was cancelled.
        }
        catch (Exception exception) when (exception is InvalidOperationException or NpgsqlException or ArgumentException)
        {
            _logger.LogWarning(exception, "Could not record ASP.NET HTTP request in PostgreSQL AI events.");
        }
    }

    private async Task<long?> SaveAsync(
        SecurityEvent entry,
        string? identityUserId = null,
        bool isSuspicious = false,
        int rapidLoginRequests = 0,
        string? username = null,
        string? alertKind = null)
    {
        try
        {
            _db.SecurityEvents.Add(entry);
            await _db.SaveChangesAsync();
            return await TryWritePostgresAiEventAsync(
                entry, identityUserId, isSuspicious, rapidLoginRequests, username, alertKind);
        }
        catch (Exception ex) when (
            ex is DbUpdateException or InvalidOperationException or NpgsqlException or ArgumentException)
        {
            _logger.LogError(ex, "Không thể lưu sự kiện an ninh.");
            _db.Entry(entry).State = EntityState.Detached;
            throw;
        }
    }

    private async Task<long?> TryWritePostgresAiEventAsync(
        SecurityEvent entry,
        string? identityUserId,
        bool isSuspicious,
        int rapidLoginRequests,
        string? username,
        string? alertKind)
    {
        try
        {
            var connectionString = PostgresConnectionFactory.ResolveNpgsqlConnectionString(_configuration);
            await using var connection = new NpgsqlConnection(connectionString);
            await connection.OpenAsync();

            var ip = IPAddress.TryParse(entry.IpAddress, out var parsedIp) ? parsedIp : null;
            var isFailedLogin = entry.EventType is "LoginFailure" or "BruteForce";
            var isBlockedLogin = entry.EventType == "LoginBlocked";
            var baselineEligible = entry.EventType == "LoginSuccess" && entry.Severity == "Info" &&
                (!entry.AnomalyScore.HasValue || entry.AnomalyScore.Value < 0.12f);
            var failedLogins5m = 0;
            var distinctRoutes10m = 0;

            if (isFailedLogin || entry.EventType.StartsWith("Login", StringComparison.Ordinal))
            {
                failedLogins5m = await _db.SecurityEvents.AsNoTracking()
                    .Where(e => (e.EventType == "LoginFailure" || e.EventType == "BruteForce") &&
                        e.OccurredAtUtc >= entry.OccurredAtUtc.AddMinutes(-5) &&
                        (e.IpAddress == entry.IpAddress || (entry.AccountKey != null && e.AccountKey == entry.AccountKey)))
                    .CountAsync();
            }

            if (!string.IsNullOrWhiteSpace(entry.RequestPath))
            {
                distinctRoutes10m = await _db.SecurityEvents.AsNoTracking()
                    .Where(e => e.OccurredAtUtc >= entry.OccurredAtUtc.AddMinutes(-10) &&
                        (e.IpAddress == entry.IpAddress || (entry.AccountKey != null && e.AccountKey == entry.AccountKey)) &&
                        e.RequestPath != null)
                    .Select(e => e.RequestPath!)
                    .Distinct()
                    .CountAsync();
            }

            await using var command = new NpgsqlCommand("""
                INSERT INTO ai."SecurityEvents"
                    ("UserId", "EventType", "Action", "TargetObject", "SourceIp", "RoutePath",
                     "StatusCode", "OccurredAt", "RowsReturned", "ResponseBytes", "DurationMs", "Success",
                     "RequestCount1m", "FailedLoginCount5m", "DistinctRoutes10m", "AccessDeniedCount5m",
                     "IsOffHours", "IsOutsideAllowedScope", "IsBaselineEligible", "GroundTruthLabel", "Metadata")
                VALUES
                    (@userId, @eventType, @action, NULL, @sourceIp, @routePath,
                     @statusCode, @occurredAt, 0, 0, 0, @success,
                     1, @failedLogins5m, @distinctRoutes10m, @accessDeniedCount5m,
                     @isOffHours, FALSE, @baselineEligible, @groundTruthLabel, @metadata::jsonb)
                RETURNING "Id";
                """, connection);

            command.Parameters.AddWithValue("userId", (object?)identityUserId ?? DBNull.Value);
            command.Parameters.AddWithValue("eventType", entry.EventType);
            command.Parameters.AddWithValue("action", isFailedLogin || isBlockedLogin ? "LOGIN_FAILURE" :
                entry.EventType == "SuspiciousRequest" ? "SUSPICIOUS_REQUEST" : "LOGIN");
            command.Parameters.Add(new NpgsqlParameter("sourceIp", NpgsqlDbType.Inet)
            {
                Value = ip is null ? DBNull.Value : ip
            });
            command.Parameters.AddWithValue("routePath", (object?)entry.RequestPath ?? DBNull.Value);
            command.Parameters.AddWithValue("statusCode", isBlockedLogin ? 423 : isFailedLogin ? 401 :
                entry.EventType == "SuspiciousRequest" ? 403 : 200);
            command.Parameters.AddWithValue("occurredAt", DateTime.SpecifyKind(entry.OccurredAtUtc, DateTimeKind.Utc));
            command.Parameters.AddWithValue("success", !isFailedLogin && !isBlockedLogin && entry.EventType != "SuspiciousRequest");
            command.Parameters.AddWithValue("failedLogins5m", failedLogins5m);
            command.Parameters.AddWithValue("distinctRoutes10m", Math.Max(1, distinctRoutes10m));
            command.Parameters.AddWithValue("accessDeniedCount5m", entry.EventType == "SuspiciousRequest" ? 1 : 0);
            var localHour = entry.LoginHourLocal ?? DateTime.SpecifyKind(entry.OccurredAtUtc, DateTimeKind.Utc).AddHours(7).Hour;
            command.Parameters.AddWithValue("isOffHours", localHour < 5 || localHour >= 23);
            command.Parameters.AddWithValue("baselineEligible", baselineEligible);
            command.Parameters.Add(new NpgsqlParameter("groundTruthLabel", NpgsqlDbType.Varchar)
            {
                Value = baselineEligible ? "NORMAL" : DBNull.Value
            });
            command.Parameters.AddWithValue("metadata", JsonSerializer.Serialize(new
            {
                source = "aspnet",
                account_hash = entry.AccountKey,
                account_label = entry.AccountLabel,
                severity = entry.Severity,
                hasDeepScore = entry.AnomalyScore.HasValue,
                recent_failures_1h = entry.RecentFailures,
                is_suspicious = isSuspicious,
                rapid_login_requests_1m = rapidLoginRequests,
                distinct_ip_count_24h = entry.DistinctIps
            }));

            var insertedId = await command.ExecuteScalarAsync();
            if (insertedId is not long eventId)
                return null;

            // ASP.NET evaluates the login/request during the same request. The durable
            // event is therefore processed here instead of waiting for a Python worker.
            var isLoginFailure = entry.EventType is "LoginFailure" or "BruteForce" or "LoginBlocked";
            var shouldAlert = isLoginFailure
                ? entry.EventType == "BruteForce"
                : entry.Severity is "Medium" or "High" or "Critical" ||
                  (entry.AnomalyScore.HasValue && entry.AnomalyScore.Value >= 0.12f);
            var risk = alertKind switch
            {
                "BRUTE_FORCE_LOGIN" => 0.80m,
                "REPEATED_FAILED_LOGIN" or "OFF_HOURS_ABNORMAL_LOGIN" => 0.90m,
                _ => entry.Severity switch
                {
                    "Critical" => 0.98m,
                    "High" => 0.90m,
                    "Medium" => 0.75m,
                    _ => 0.0m
                }
            };
            if (alertKind is null && entry.AnomalyScore.HasValue)
                risk = Math.Max(risk, (decimal)Math.Clamp(0.55f + entry.AnomalyScore.Value, 0.55f, 0.99f));

            if (shouldAlert)
            {
                var evidence = JsonSerializer.Serialize(new
                {
                    source = "aspnet-request-pipeline",
                    username,
                    login_hour_local = entry.LoginHourLocal,
                    recent_failures = entry.RecentFailures,
                    is_suspicious = isSuspicious,
                    one_hour_lockout_recent = alertKind == "REPEATED_FAILED_LOGIN",
                    rapid_login_requests_1m = rapidLoginRequests,
                    new_ip = entry.NewIp,
                    recent_logins = entry.RecentLogins,
                    distinct_ips = entry.DistinctIps,
                    autoencoder_error = entry.AnomalyScore,
                    request_path = entry.RequestPath
                });
                await using var alert = new NpgsqlCommand("""
                    INSERT INTO ai."SecurityAlerts"
                        ("EventId", "UserId", "LoaiHanhVi", "RiskScore", "NguyenNhanGiaiThich",
                         "YeuCauKichHoatRLS", "TrangThaiXuLy", "MucDoCanhBao", "AnomalyScore",
                         "ModelVersion", "Evidence", "KhuyenNghi")
                    VALUES (@eventId, @userId, @kind, @risk, @detail, FALSE, 'CHUA_XU_LY', @severity,
                            @anomalyScore, @modelVersion, CAST(@evidence AS jsonb),
                            'Admin xác minh nhật ký và bối cảnh đăng nhập trước khi xử lý.')
                    ON CONFLICT ("EventId") WHERE "EventId" IS NOT NULL DO NOTHING;
                    """, connection);
                alert.Parameters.AddWithValue("eventId", eventId);
                alert.Parameters.AddWithValue("userId", (object?)identityUserId ?? DBNull.Value);
                alert.Parameters.AddWithValue("kind", alertKind ?? entry.EventType);
                alert.Parameters.AddWithValue("risk", risk);
                alert.Parameters.AddWithValue("detail", entry.Detail ?? "Phát hiện hành vi đăng nhập hoặc request bất thường.");
                alert.Parameters.AddWithValue("severity", entry.Severity switch
                {
                    "Critical" => "NGHIEM_TRONG", "High" => "CAO", "Medium" => "TRUNG_BINH", _ => "THAP"
                });
                alert.Parameters.AddWithValue("anomalyScore", (object?)(entry.AnomalyScore.HasValue
                    ? (double?)Math.Clamp(entry.AnomalyScore.Value, 0f, 1f) : null) ?? DBNull.Value);
                alert.Parameters.AddWithValue("modelVersion", entry.AnomalyScore.HasValue
                    ? "aspnet-login-autoencoder-v1" : "aspnet-security-rules-v1");
                alert.Parameters.AddWithValue("evidence", evidence);
                await alert.ExecuteNonQueryAsync();
            }

            await using var processed = new NpgsqlCommand("""
                UPDATE ai."SecurityEvents"
                SET "ProcessingStatus" = 'PROCESSED', "ProcessedAt" = NOW(), "AIProcessedAt" = NOW(),
                    "AIModelScore" = @modelScore, "ProcessingAttempts" = "ProcessingAttempts" + 1,
                    "LastProcessingError" = NULL
                WHERE "Id" = @eventId;
                """, connection);
            decimal? normalizedScore = entry.AnomalyScore.HasValue
                ? (decimal)Math.Clamp((double)entry.AnomalyScore.Value, 0, 1)
                : null;
            processed.Parameters.AddWithValue("modelScore", (object?)normalizedScore ?? DBNull.Value);
            processed.Parameters.AddWithValue("eventId", eventId);
            await processed.ExecuteNonQueryAsync();
            return eventId;
        }
        catch (Exception exception) when (exception is InvalidOperationException or NpgsqlException or ArgumentException)
        {
            // Keep the primary ASP.NET security log even if the separate AI database is unavailable.
            _logger.LogWarning(exception, "Could not forward security event {EventType} to PostgreSQL AI schema.", entry.EventType);
            return null;
        }
    }

    private async Task ApplyHttpSecurityResponseAsync(NpgsqlConnection connection, long eventId, string userId,
        int statusCode, CancellationToken cancellationToken)
    {
        await using var command = new NpgsqlCommand("""
            SELECT COUNT(*) FILTER (WHERE "StatusCode" = 403),
                   COUNT(*) FILTER (WHERE "ResponseBytes" >= 50000000),
                   COUNT(*) FILTER (WHERE "OccurredAt" >= NOW() - INTERVAL '1 minute'),
                   COALESCE(SUM(CASE WHEN COALESCE("Metadata"->>'room_query_rows', '') ~ '^[0-9]+$'
                       AND "OccurredAt" >= NOW() - INTERVAL '10 minutes'
                       THEN ("Metadata"->>'room_query_rows')::bigint ELSE 0 END), 0)::bigint,
                   COALESCE(SUM(CASE WHEN COALESCE("Metadata"->>'sensitive_query_rows', '') ~ '^[0-9]+$'
                       AND "OccurredAt" >= NOW() - INTERVAL '10 minutes'
                       THEN ("Metadata"->>'sensitive_query_rows')::bigint ELSE 0 END), 0)::bigint
            FROM ai."SecurityEvents"
            WHERE "UserId" = @userId AND "OccurredAt" >= NOW() - INTERVAL '24 hours';
            """, connection);
        command.Parameters.AddWithValue("userId", userId);
        long denied24Hours;
        long hugeResponses24Hours;
        long requestsPerMinute;
        long roomRows10Minutes;
        long sensitiveRows10Minutes;
        await using (var reader = await command.ExecuteReaderAsync(cancellationToken))
        {
            if (!await reader.ReadAsync(cancellationToken)) return;
            denied24Hours = reader.GetInt64(0);
            hugeResponses24Hours = reader.GetInt64(1);
            requestsPerMinute = reader.GetInt64(2);
            roomRows10Minutes = reader.GetInt64(3);
            sensitiveRows10Minutes = reader.GetInt64(4);
        }

        string? actionNote = null;
        TimeSpan? lockDuration = null;
        if (requestsPerMinute >= 500 || sensitiveRows10Minutes >= 500 || roomRows10Minutes >= 500)
        {
            lockDuration = TimeSpan.FromDays(1);
            actionNote = $"AI đã khóa đăng nhập 24 giờ sau khi ghi nhận {requestsPerMinute:N0} request/phút, {roomRows10Minutes:N0} dòng dữ liệu phòng và {sensitiveRows10Minutes:N0} dòng dữ liệu nhạy cảm trong 10 phút; các phiên hiện có đã bị kết thúc.";
        }
        else if (hugeResponses24Hours >= 3 && denied24Hours >= 10)
        {
            lockDuration = TimeSpan.FromDays(1);
            actionNote = "AI đã khóa đăng nhập 24 giờ vì phát hiện nhiều lần truy cập bị từ chối và truyền lượng dữ liệu lớn. Các phiên đang hoạt động đã bị kết thúc.";
        }
        else if (denied24Hours >= 10 || hugeResponses24Hours >= 3)
        {
            lockDuration = TimeSpan.FromDays(1);
            actionNote = hugeResponses24Hours >= 3
                ? "AI đã khóa đăng nhập 24 giờ sau nhiều lần truyền lượng dữ liệu lớn. Các phiên đang hoạt động đã bị kết thúc."
                : "AI đã khóa đăng nhập 24 giờ sau nhiều lần truy cập bị từ chối. Các phiên đang hoạt động đã bị kết thúc.";
        }
        else if (statusCode == 403 && denied24Hours >= 3)
        {
            lockDuration = TimeSpan.FromHours(1);
            actionNote = "AI đã khóa đăng nhập 1 giờ sau nhiều lần truy cập ngoài quyền hạn. Các phiên đang hoạt động đã bị kết thúc.";
        }
        else if (requestsPerMinute >= 180 || sensitiveRows10Minutes >= 300 || roomRows10Minutes >= 200)
        {
            lockDuration = TimeSpan.FromHours(1);
            actionNote = $"AI đã khóa đăng nhập 1 giờ sau khi ghi nhận {requestsPerMinute:N0} request/phút, {roomRows10Minutes:N0} dòng dữ liệu phòng và {sensitiveRows10Minutes:N0} dòng dữ liệu nhạy cảm trong 10 phút; các phiên hiện có đã bị kết thúc.";
        }

        if (lockDuration.HasValue)
        {
            var user = await _userManager.FindByIdAsync(userId);
            if (user is null) return;

            if (await _userManager.IsInRoleAsync(user, "Admin"))
            {
                actionNote = "AI phát hiện hành vi bất thường nhưng không tự động khóa tài khoản Admin; cần quản trị viên rà soát.";
            }
            else
            {
                var proposedEnd = DateTimeOffset.UtcNow.Add(lockDuration.Value);
                var lockoutEnd = user.LockoutEnd is { } existingEnd && existingEnd > proposedEnd
                    ? existingEnd
                    : proposedEnd;

                var enabled = await _userManager.SetLockoutEnabledAsync(user, true);
                var locked = await _userManager.SetLockoutEndDateAsync(user, lockoutEnd);
                var sessionsRevoked = await _userManager.UpdateSecurityStampAsync(user);
                if (!enabled.Succeeded || !locked.Succeeded || !sessionsRevoked.Succeeded)
                {
                    var errors = enabled.Errors.Concat(locked.Errors).Concat(sessionsRevoked.Errors)
                        .Select(error => error.Code);
                    _logger.LogError("Automatic security response failed for account {UserId}: {Errors}",
                        userId, string.Join("; ", errors));
                    actionNote = "AI phát hiện hành vi nguy hiểm nhưng không thể áp dụng đầy đủ khóa tài khoản và kết thúc phiên; cần kiểm tra cấu hình Identity.";
                }
            }
        }

        if (actionNote is not null)
            await UpdateAutomaticActionNoteAsync(eventId, actionNote);
    }

    private async Task UpdateAutomaticActionNoteAsync(long eventId, string advice)
    {
        try
        {
            await using var connection = new NpgsqlConnection(
                PostgresConnectionFactory.ResolveNpgsqlConnectionString(_configuration));
            await connection.OpenAsync();
            await using var command = new NpgsqlCommand("""
                WITH changed AS (
                    UPDATE ai."SecurityAlerts"
                    SET "TrangThaiXuLy" = 'DA_XU_LY', "KhuyenNghi" = @advice
                    WHERE "EventId" = @eventId
                    RETURNING "Id", "UserId", "RiskScore", "MucDoCanhBao",
                              "NguyenNhanGiaiThich", "Evidence"
                )
                UPDATE ai."AdminNotifications" n
                SET "Message" = format(
                        'Tài khoản: %s | Mức độ: %s | RiskScore: %s | Lý do: %s | Khuyến nghị: %s',
                        COALESCE(NULLIF(c."Evidence"->>'username', ''), c."UserId", 'Không xác định'),
                        c."MucDoCanhBao", c."RiskScore", c."NguyenNhanGiaiThich", @advice),
                    "Payload" = n."Payload" || jsonb_build_object(
                        'Username', COALESCE(NULLIF(c."Evidence"->>'username', ''), c."UserId"),
                        'RiskScore', c."RiskScore",
                        'SeverityLevel', c."MucDoCanhBao",
                        'Reason', c."NguyenNhanGiaiThich",
                        'Action', @advice)
                FROM changed c
                WHERE n."SourceTable" = 'SecurityAlerts' AND n."SourceId" = c."Id"::text;
                """, connection);
            command.Parameters.AddWithValue("eventId", eventId);
            command.Parameters.AddWithValue("advice", advice);
            await command.ExecuteNonQueryAsync();
        }
        catch (Exception exception) when (exception is NpgsqlException or InvalidOperationException or ArgumentException)
        {
            _logger.LogWarning(exception, "Could not save automatic security action for event {EventId}.", eventId);
        }
    }
}
