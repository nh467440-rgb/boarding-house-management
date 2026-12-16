using BaiCuoiKy.Models;
using BaiCuoiKy.Controllers;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using BaiCuoiKy.Services;
using BaiCuoiKy.Services.Ai;
using System.Text.RegularExpressions;
using System.Text;
using System.Diagnostics;
using System.Security.Claims;

AppContext.SetSwitch("Npgsql.EnableLegacyTimestampBehavior", true);

var builder = WebApplication.CreateBuilder(args);

// 1. DATABASE
var postgresConnectionString = builder.Configuration.GetConnectionString("PostgreSqlConnection");
if (string.IsNullOrWhiteSpace(postgresConnectionString))
    postgresConnectionString = builder.Configuration.GetConnectionString("DefaultConnection");
if (string.IsNullOrWhiteSpace(postgresConnectionString))
    postgresConnectionString = builder.Configuration["AI:PostgreSqlConnectionString"];
if (string.IsNullOrWhiteSpace(postgresConnectionString))
    postgresConnectionString = Environment.GetEnvironmentVariable("PG_DSN");

var npgsqlConnectionString = PostgresConnectionFactory.ToNpgsqlConnectionString(postgresConnectionString);
builder.Services.AddDbContext<AppDbContext>(options => options.UseNpgsql(npgsqlConnectionString));

// Đăng ký OllamaService kèm HttpClient
builder.Services.AddHttpClient<OllamaService>();

// 2. IDENTITY
builder.Services.AddIdentity<ApplicationUser, IdentityRole>(options =>
{
    options.Password.RequireDigit = false;
    options.Password.RequiredLength = 6;
    options.Password.RequireNonAlphanumeric = false;
    options.Password.RequireUppercase = false;
    options.Password.RequireLowercase = false;
    options.Lockout.AllowedForNewUsers = true;
    options.Lockout.MaxFailedAccessAttempts = 5;
    options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(10);
})
.AddEntityFrameworkStores<AppDbContext>()
.AddDefaultTokenProviders();

// 3. COOKIE CONFIG
builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/Account/Login";
    options.AccessDeniedPath = "/Account/Login";
    options.LogoutPath = "/Account/Logout";

    options.Cookie.HttpOnly = true;
    options.ExpireTimeSpan = TimeSpan.FromDays(7);
    options.SlidingExpiration = true;
});

// 4. MVC & AI SERVICES
builder.Services.AddControllersWithViews();
builder.Services.AddScoped<SecurityAnomalyDetector>();
builder.Services.AddSingleton<DeepBehaviorModel>();
builder.Services.AddSingleton<NativeAiModelStore>();
builder.Services.AddScoped<BusinessAnomalyController>();
builder.Services.AddScoped<ForecastController>();
builder.Services.AddHostedService<AiBusinessBackgroundService>();
builder.Services.AddHostedService<SecurityAiBackgroundService>();
builder.Services.AddHttpContextAccessor();

var app = builder.Build();

// 5. PIPELINE
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();

app.UseRouting();

// Middleware phát hiện dấu hiệu bất thường (SQLi, XSS, Path Traversal)
app.Use(async (context, next) =>
{
    var target = (context.Request.Path.Value ?? "") + (context.Request.QueryString.Value ?? "");
    if (context.Request.ContentLength is > 0 and <= 16384)
    {
        context.Request.EnableBuffering();
        using var reader = new StreamReader(context.Request.Body, Encoding.UTF8, detectEncodingFromByteOrderMarks: false, bufferSize: 1024, leaveOpen: true);
        target += " " + await reader.ReadToEndAsync();
        context.Request.Body.Position = 0;
    }
    target = target.ToLowerInvariant();
    var signals = new (string Pattern, string Name)[]
    {
        (@"(%27|')\s*(or|and)\s+\w+\s*=", "Dấu hiệu SQL injection"),
        (@"union(\+|%20|\s)+select", "Dấu hiệu UNION SELECT"),
        (@"<script|%3cscript", "Dấu hiệu chèn script"),
        (@"\.\./|%2e%2e", "Dấu hiệu path traversal"),
        (@"(--|;--|/\*)", "Dấu hiệu cú pháp truy vấn bất thường")
    };
    var signal = signals.FirstOrDefault(s => Regex.IsMatch(target, s.Pattern, RegexOptions.IgnoreCase));
    if (signal.Name != null)
    {
        var detector = context.RequestServices.GetRequiredService<SecurityAnomalyDetector>();
        var ip = context.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        await detector.RecordSuspiciousRequestAsync(ip, context.Request.Path.Value ?? "/", signal.Name);
    }
    await next();
});

app.UseAuthentication();

// Middleware ghi nhận telemetry lưu lượng request cho AI Security
app.Use(async (context, next) =>
{
    var path = context.Request.Path.Value ?? "/";
    var isAiAdminPage = path.StartsWith("/Security", StringComparison.OrdinalIgnoreCase) ||
                        path.StartsWith("/Forecast", StringComparison.OrdinalIgnoreCase) ||
                        path.StartsWith("/BusinessAnomaly", StringComparison.OrdinalIgnoreCase) ||
                        path.StartsWith("/AdminAiNotifications", StringComparison.OrdinalIgnoreCase);
    if (isAiAdminPage)
    {
        await next();
        return;
    }

    var timer = Stopwatch.StartNew();
    var originalResponseBody = context.Response.Body;
    var countedResponseBody = new CountingResponseStream(originalResponseBody);
    context.Response.Body = countedResponseBody;
    try
    {
        await next();
    }
    finally
    {
        context.Response.Body = originalResponseBody;
        timer.Stop();
    }

    var detector = context.RequestServices.GetRequiredService<SecurityAnomalyDetector>();
    var ip = context.Connection.RemoteIpAddress?.ToString() ?? "unknown";
    var userId = context.User.FindFirstValue(ClaimTypes.NameIdentifier);
    var privileged = context.User.IsInRole("Admin") && path.StartsWith("/Admin", StringComparison.OrdinalIgnoreCase);
    await detector.RecordHttpRequestAsync(userId, ip, path, context.Request.Method,
        context.Response.StatusCode, countedResponseBody.BytesWritten, timer.Elapsed.TotalMilliseconds,
        privileged, databaseAudit: null, cancellationToken: context.RequestAborted);
});

app.UseAuthorization();

// 6. ROUTE
app.MapControllers();
app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

// 7. SEED ROLE
using (var scope = app.Services.CreateScope())
{
    var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
    var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();

    if (!await roleManager.RoleExistsAsync("Admin"))
        await roleManager.CreateAsync(new IdentityRole("Admin"));

    if (!await roleManager.RoleExistsAsync("User"))
        await roleManager.CreateAsync(new IdentityRole("User"));

    if (!await roleManager.RoleExistsAsync("Khachthue"))
        await roleManager.CreateAsync(new IdentityRole("Khachthue"));

    if (!await roleManager.RoleExistsAsync("Customer"))
        await roleManager.CreateAsync(new IdentityRole("Customer"));

    var adminEmail = "admin@gmail.com";
    var admin = await userManager.FindByEmailAsync(adminEmail);

    if (admin == null)
    {
        var newAdmin = new ApplicationUser
        {
            UserName = adminEmail,
            Email = adminEmail,
            FullName = "Admin"
        };

        await userManager.CreateAsync(newAdmin, "Admin@123");
        await userManager.AddToRoleAsync(newAdmin, "Admin");
    }
}

app.Run();
