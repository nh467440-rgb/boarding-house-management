using System;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;
using Npgsql;

namespace BaiCuoiKy.Services
{
    public static class PostgresRlsContext
    {
        public static async Task ApplyAsync(
            NpgsqlConnection connection,
            ClaimsPrincipal? user,
            CancellationToken cancellationToken = default)
        {
            if (connection == null) return;

            var userId = user?.FindFirstValue(ClaimTypes.NameIdentifier) ?? user?.Identity?.Name ?? "anonymous";
            var role = user?.FindFirstValue(ClaimTypes.Role) ?? (user?.IsInRole("Admin") == true ? "Admin" : "User");
            var isAdmin = user?.IsInRole("Admin") == true || string.Equals(role, "Admin", StringComparison.OrdinalIgnoreCase);

            try
            {
                await using var command = new NpgsqlCommand(@"
                    SELECT set_config('app.current_user_id', @userId, false),
                           set_config('app.current_user_role', @role, false),
                           set_config('app.is_admin', @isAdmin, false);", connection);
                command.Parameters.AddWithValue("userId", userId);
                command.Parameters.AddWithValue("role", role);
                command.Parameters.AddWithValue("isAdmin", isAdmin ? "true" : "false");
                await command.ExecuteNonQueryAsync(cancellationToken);
            }
            catch
            {
                // Silently ignore if session variables are unsupported or already set
            }
        }
    }
}
