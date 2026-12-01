using Application.GameData;

namespace Api.BackgroundServices;

/// <summary>
/// Runs a game-data sync once at startup, then daily at a configured local hour
/// (default 10:00 Europe/Brussels). See ADR 0001 / ADR 0003.
/// </summary>
public sealed class GameDataSyncHostedService(
    IServiceScopeFactory scopeFactory,
    IConfiguration config,
    ILogger<GameDataSyncHostedService> logger) : BackgroundService
{
    private readonly int _hour = config.GetValue("Sync:Hour", 10);
    private readonly TimeZoneInfo _tz = ResolveTimeZone(config.GetValue("Sync:TimeZone", "Europe/Brussels")!);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Boot pass: make sure the cache is populated as soon as the API is up.
        await RunSyncAsync(stoppingToken);

        while (!stoppingToken.IsCancellationRequested)
        {
            TimeSpan delay = TimeUntilNextRun();
            logger.LogInformation("Next game-data sync in {Delay} (at {Hour:00}:00 {Tz}).", delay, _hour, _tz.Id);

            try
            {
                await Task.Delay(delay, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }

            await RunSyncAsync(stoppingToken);
        }
    }

    private async Task RunSyncAsync(CancellationToken ct)
    {
        try
        {
            using IServiceScope scope = scopeFactory.CreateScope();
            var sync = scope.ServiceProvider.GetRequiredService<IGameDataSyncService>();
            await sync.SyncAsync(ct: ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            // shutting down
        }
        catch (Exception ex)
        {
            // Never let a sync failure take down the host; try again on the next tick.
            logger.LogError(ex, "Game-data sync failed; will retry on the next schedule.");
        }
    }

    private TimeSpan TimeUntilNextRun()
    {
        DateTime nowLocal = TimeZoneInfo.ConvertTime(DateTime.UtcNow, _tz);
        DateTime nextLocal = nowLocal.Date.AddHours(_hour);
        if (nextLocal <= nowLocal)
            nextLocal = nextLocal.AddDays(1);

        DateTimeOffset nextUtc = new(nextLocal, _tz.GetUtcOffset(nextLocal));
        TimeSpan delay = nextUtc.UtcDateTime - DateTime.UtcNow;
        return delay > TimeSpan.Zero ? delay : TimeSpan.FromMinutes(1);
    }

    private static TimeZoneInfo ResolveTimeZone(string id)
    {
        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById(id);
        }
        catch (TimeZoneNotFoundException)
        {
            return TimeZoneInfo.Utc;
        }
    }
}
