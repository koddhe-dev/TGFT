using Application.Spotchecks;

namespace Api.BackgroundServices;

/// <summary>
/// Retention for spotchecks (ADR 0011): a spot is kept at most N days (default 10), then purged with
/// its images, slots and attempts (FK cascade). Runs once at startup, then every 24 h. The uploaded
/// image files on the volume are left in place — harmless orphans, cleaned by ops if needed.
/// </summary>
public sealed class SpotcheckRetentionHostedService(
    IServiceScopeFactory scopeFactory,
    IConfiguration config,
    ILogger<SpotcheckRetentionHostedService> logger) : BackgroundService
{
    private readonly int _days = config.GetValue("Spotcheck:RetentionDays", 10);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            await PurgeAsync(stoppingToken);
            try
            {
                await Task.Delay(TimeSpan.FromHours(24), stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }

    private async Task PurgeAsync(CancellationToken ct)
    {
        try
        {
            using IServiceScope scope = scopeFactory.CreateScope();
            var repo = scope.ServiceProvider.GetRequiredService<ISpotcheckRepository>();
            int removed = await repo.DeleteExpiredAsync(_days, ct);
            if (removed > 0)
                logger.LogInformation("Spotcheck retention: purged {Count} spot(s) older than {Days} days.", removed, _days);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            // shutting down
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Spotcheck retention purge failed; will retry on the next tick.");
        }
    }
}
