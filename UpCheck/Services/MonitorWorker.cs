using Microsoft.EntityFrameworkCore;
using UpCheck.Data;
using UpCheck.Models;

namespace UpCheck.Services;

public class MonitorWorker(IServiceScopeFactory scopeFactory, ILogger<MonitorWorker> logger)
    : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(60);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        logger.LogInformation("MonitorWorker started (interval: {Seconds}s).", Interval.TotalSeconds);

        using var timer = new PeriodicTimer(Interval);
        while (!stoppingToken.IsCancellationRequested)
        {
            await RunChecksAsync(stoppingToken);
            if (!await timer.WaitForNextTickAsync(stoppingToken))
                break;
        }
    }

    private async Task RunChecksAsync(CancellationToken ct)
    {
        using var scope = scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<UpCheckDb>();
        var checker = scope.ServiceProvider.GetRequiredService<SiteChecker>();
        var alerts = scope.ServiceProvider.GetRequiredService<AlertService>();

        var sites = await db.Sites.ToListAsync(ct);
        foreach (var site in sites)
        {
            var (isValid, uri, error) = await UrlValidator.ValidatePublicUrlAsync(site.Url, ct);
            if (!isValid || uri is null)
            {
                logger.LogWarning("Skipping invalid site {Url}: {Error}", site.Url, error);
                continue;
            }

            var previous = await db.Checks
                .Where(c => c.MonitoredSiteId == site.Id)
                .OrderByDescending(c => c.CheckedAt)
                .FirstOrDefaultAsync(ct);

            var result = await checker.CheckAsync(uri, ct);

            db.Checks.Add(new CheckRecord
            {
                MonitoredSiteId = site.Id,
                IsUp = result.IsUp,
                StatusCode = result.StatusCode,
                Reason = result.Reason,
                LatencyMs = result.LatencyMs,
                IsSlow = result.IsSlow,
                CheckedAt = result.CheckedAt
            });
            await db.SaveChangesAsync(ct);

            if (previous is not null && previous.IsUp != result.IsUp)
            {
                await alerts.SendStatusChangeAsync(
                    site.Url, result.IsUp, result.StatusCode, result.Reason, result.LatencyMs, ct);
            }
        }
    }
}
