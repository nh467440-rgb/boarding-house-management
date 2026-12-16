using System;
using Microsoft.Extensions.Configuration;
using Npgsql;

namespace BaiCuoiKy.Services
{
    public static class PostgresConnectionFactory
    {
        public static string ToNpgsqlConnectionString(string rawConnectionString)
        {
            if (string.IsNullOrWhiteSpace(rawConnectionString))
                return string.Empty;

            var trimmed = rawConnectionString.Trim();
            if (trimmed.StartsWith("postgres://", StringComparison.OrdinalIgnoreCase) ||
                trimmed.StartsWith("postgresql://", StringComparison.OrdinalIgnoreCase))
            {
                try
                {
                    var uri = new Uri(trimmed);
                    var builder = new NpgsqlConnectionStringBuilder
                    {
                        Host = uri.Host,
                        Port = uri.Port > 0 ? uri.Port : 5432,
                        Database = uri.AbsolutePath.TrimStart('/')
                    };

                    if (!string.IsNullOrEmpty(uri.UserInfo))
                    {
                        var parts = uri.UserInfo.Split(':', 2);
                        builder.Username = Uri.UnescapeDataString(parts[0]);
                        if (parts.Length > 1)
                            builder.Password = Uri.UnescapeDataString(parts[1]);
                    }

                    // Query parameters in URI
                    if (!string.IsNullOrEmpty(uri.Query))
                    {
                        var query = uri.Query.TrimStart('?').Split('&');
                        foreach (var param in query)
                        {
                            var kv = param.Split('=', 2);
                            if (kv.Length == 2 && kv[0].Equals("sslmode", StringComparison.OrdinalIgnoreCase))
                            {
                                if (Enum.TryParse<SslMode>(kv[1], true, out var sslMode))
                                    builder.SslMode = sslMode;
                            }
                        }
                    }

                    return builder.ConnectionString;
                }
                catch
                {
                    // If parsing as URI fails, return as-is
                    return trimmed;
                }
            }

            return trimmed;
        }

        public static string ResolveNpgsqlConnectionString(IConfiguration configuration)
        {
            var connStr = configuration.GetConnectionString("PostgreSqlConnection");
            if (string.IsNullOrWhiteSpace(connStr))
                connStr = configuration.GetConnectionString("DefaultConnection");
            if (string.IsNullOrWhiteSpace(connStr))
                connStr = configuration["AI:PostgreSqlConnectionString"];
            if (string.IsNullOrWhiteSpace(connStr))
                connStr = Environment.GetEnvironmentVariable("PG_DSN");

            if (string.IsNullOrWhiteSpace(connStr))
                connStr = "Host=localhost;Port=5432;Database=BaiCuoiKyPG;Username=postgres;Password=123456";

            return ToNpgsqlConnectionString(connStr);
        }
    }
}
