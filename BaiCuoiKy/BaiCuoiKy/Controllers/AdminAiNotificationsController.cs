using BaiCuoiKy.Models.ViewModel;
using BaiCuoiKy.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Npgsql;

namespace BaiCuoiKy.Controllers;

[Authorize(Roles = "Admin")]
public sealed class AdminAiNotificationsController : Controller
{
    private readonly IConfiguration _configuration;
    private readonly ILogger<AdminAiNotificationsController> _logger;

    public AdminAiNotificationsController(
        IConfiguration configuration,
        ILogger<AdminAiNotificationsController> logger)
    {
        _configuration = configuration;
        _logger = logger;
    }

    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var notifications = new List<AiAdminNotification>();
        try
        {
            await using var connection = new NpgsqlConnection(
                PostgresConnectionFactory.ResolveNpgsqlConnectionString(_configuration));
            await connection.OpenAsync(cancellationToken);

            await using (var command = new NpgsqlCommand("""
                SELECT n."Id", n."NotificationType", n."Title",
                       CASE WHEN n."NotificationType" = 'BUSINESS_ANOMALY' AND b."Id" IS NOT NULL THEN
                           concat('Bản ghi ', b."SourceTable", ' #', b."SourceId",
                               ' | RiskScore: ', to_char(b."AnomalyScore", 'FM0D0000'),
                               ' | Mức độ: ', CASE WHEN b."AnomalyScore" >= 0.95 THEN 'CRITICAL'
                                                   WHEN b."AnomalyScore" >= 0.85 THEN 'HIGH'
                                                   WHEN b."AnomalyScore" >= 0.75 THEN 'MEDIUM' ELSE 'LOW' END,
                               ' | Lý do: ',
                               COALESCE((SELECT string_agg(detail, '; ')
                                   FROM jsonb_array_elements_text(
                                       CASE WHEN jsonb_typeof(b."Explanation"->'summary') = 'array'
                                            THEN b."Explanation"->'summary' ELSE '[]'::jsonb END
                                   ) AS explanations(detail)),
                                   'Mô hình nhận thấy bản ghi khác thường; cần đối chiếu chứng từ gốc.'))
                       ELSE n."Message" END AS "Message",
                       n."Severity", n."CreatedAt", n."IsRead"
                FROM ai."AdminNotifications" n
                LEFT JOIN ai."BusinessAnomalies" b
                    ON n."NotificationType" = 'BUSINESS_ANOMALY' AND b."Id"::text = n."SourceId"
                ORDER BY n."CreatedAt" DESC, n."Id" DESC
                LIMIT 200;
                """, connection))
            await using (var reader = await command.ExecuteReaderAsync(cancellationToken))
            {
                while (await reader.ReadAsync(cancellationToken))
                {
                    notifications.Add(new AiAdminNotification
                    {
                        Id = reader.GetInt64(0),
                        NotificationType = reader.GetString(1),
                        Title = reader.GetString(2),
                        Message = reader.GetString(3),
                        Severity = reader.GetString(4),
                        CreatedAt = reader.GetDateTime(5),
                        IsRead = reader.GetBoolean(6)
                    });
                }
            }

            ViewBag.UnreadCount = notifications.Count(item => !item.IsRead);
        }
        catch (Exception exception) when (exception is InvalidOperationException or NpgsqlException)
        {
            _logger.LogError(exception, "Cannot load AI notifications from PostgreSQL.");
            ViewBag.DatabaseUnavailable = true;
            ViewBag.UnreadCount = 0;
        }

        return View(notifications);
    }

    [HttpGet]
    public async Task<IActionResult> LatestId(CancellationToken cancellationToken)
    {
        try
        {
            await using var connection = new NpgsqlConnection(
                PostgresConnectionFactory.ResolveNpgsqlConnectionString(_configuration));
            await connection.OpenAsync(cancellationToken);
            await using var command = new NpgsqlCommand(
                "SELECT COALESCE(MAX(\"Id\"), 0) FROM ai.\"AdminNotifications\";",
                connection);
            var latestId = Convert.ToInt64(await command.ExecuteScalarAsync(cancellationToken));
            return Json(new { latestId });
        }
        catch (Exception exception) when (exception is InvalidOperationException or NpgsqlException)
        {
            _logger.LogError(exception, "Cannot check for new AI notifications.");
            return StatusCode(StatusCodes.Status503ServiceUnavailable);
        }
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkRead(long id, CancellationToken cancellationToken)
    {
        try
        {
            await using var connection = new NpgsqlConnection(
                PostgresConnectionFactory.ResolveNpgsqlConnectionString(_configuration));
            await connection.OpenAsync(cancellationToken);
            await using var command = new NpgsqlCommand("""
                UPDATE ai."AdminNotifications"
                SET "IsRead" = TRUE, "ReadAt" = NOW()
                WHERE "Id" = @id AND "IsRead" = FALSE;
                """, connection);
            command.Parameters.AddWithValue("id", id);
            await command.ExecuteNonQueryAsync(cancellationToken);
        }
        catch (Exception exception) when (exception is InvalidOperationException or NpgsqlException)
        {
            _logger.LogError(exception, "Cannot mark AI notification {NotificationId} as read.", id);
            TempData["AiNotificationError"] = "Không thể cập nhật thông báo. Hãy kiểm tra kết nối PostgreSQL.";
        }

        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkAllRead(CancellationToken cancellationToken)
    {
        try
        {
            await using var connection = new NpgsqlConnection(
                PostgresConnectionFactory.ResolveNpgsqlConnectionString(_configuration));
            await connection.OpenAsync(cancellationToken);
            await using var command = new NpgsqlCommand("""
                UPDATE ai."AdminNotifications"
                SET "IsRead" = TRUE, "ReadAt" = NOW()
                WHERE "IsRead" = FALSE;
                """, connection);
            await command.ExecuteNonQueryAsync(cancellationToken);
        }
        catch (Exception exception) when (exception is InvalidOperationException or NpgsqlException)
        {
            _logger.LogError(exception, "Cannot mark all AI notifications as read.");
            TempData["AiNotificationError"] = "Không thể cập nhật thông báo. Hãy kiểm tra kết nối PostgreSQL.";
        }

        return RedirectToAction(nameof(Index));
    }
}
