using System.Security.Claims;
using BaiCuoiKy.Controllers;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace BaiCuoiKy.Services.Ai;

public sealed class AiBusinessBackgroundService : BackgroundService
{
    private static readonly TimeSpan CheckInterval = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan BusinessScanInterval = TimeSpan.FromHours(6);
    private static readonly TimeSpan ForecastInterval = TimeSpan.FromHours(24);
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<AiBusinessBackgroundService> _logger;
    private DateTime _lastBusinessScanUtc = DateTime.MinValue;
    private DateTime _lastForecastUtc = DateTime.MinValue;

    public AiBusinessBackgroundService(
        IServiceScopeFactory scopeFactory,
        ILogger<AiBusinessBackgroundService> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await Task.Delay(TimeSpan.FromSeconds(15), stoppingToken);
        _logger.LogInformation(
            "AI #4/#5 background worker started; business scans every {BusinessHours} hours and forecasts every {ForecastHours} hours while the host is running.",
            BusinessScanInterval.TotalHours,
            ForecastInterval.TotalHours);

        using var timer = new PeriodicTimer(CheckInterval);
        while (!stoppingToken.IsCancellationRequested)
        {
            if (DateTime.UtcNow - _lastBusinessScanUtc >= BusinessScanInterval)
            {
                _lastBusinessScanUtc = DateTime.UtcNow;
                try
                {
                    await RunBusinessScanAsync(stoppingToken);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception exception)
                {
                    _logger.LogError(exception, "AI #4 scheduled business scan failed; it will retry after {IntervalHours} hours.",
                        BusinessScanInterval.TotalHours);
                }
            }

            if (DateTime.UtcNow - _lastForecastUtc >= ForecastInterval)
            {
                _lastForecastUtc = DateTime.UtcNow;
                try
                {
                    await RunForecastAsync(stoppingToken);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception exception)
                {
                    _logger.LogError(exception, "AI #5 scheduled forecast failed; it will retry after {IntervalHours} hours.",
                        ForecastInterval.TotalHours);
                }
            }

            try
            {
                await timer.WaitForNextTickAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
        }
    }

    private async Task RunBusinessScanAsync(CancellationToken cancellationToken)
    {
        await using var scope = _scopeFactory.CreateAsyncScope();
        var controller = scope.ServiceProvider.GetRequiredService<BusinessAnomalyController>();
        SetBackgroundAdmin(controller);

        var result = await controller.RunScheduledScanAsync(cancellationToken);
        _lastBusinessScanUtc = DateTime.UtcNow;
        _logger.LogInformation(
            "AI #4 scanned {Rows} business records and created or refreshed {Alerts} anomaly alerts (rules-only: {RulesOnly}).",
            result.Scanned,
            result.Found,
            result.UsedRulesOnly);
    }

    private async Task RunForecastAsync(CancellationToken cancellationToken)
    {
        await using var scope = _scopeFactory.CreateAsyncScope();
        var controller = scope.ServiceProvider.GetRequiredService<ForecastController>();
        SetBackgroundAdmin(controller);

        var written = await controller.RunScheduledForecastAsync(cancellationToken);
        _lastForecastUtc = DateTime.UtcNow;
        _logger.LogInformation("AI #5 wrote or refreshed {Forecasts} forecast values.", written);
    }

    private static void SetBackgroundAdmin(Controller controller)
    {
        var identity = new ClaimsIdentity(
        [
            new Claim(ClaimTypes.NameIdentifier, "ai-background-service"),
            new Claim(ClaimTypes.Name, "AI Background Service"),
            new Claim(ClaimTypes.Role, "Admin")
        ],
        authenticationType: "BackgroundService");

        controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(identity)
            }
        };
    }
}
