using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace MasonLab.Webhooks.Signatures.EntityFrameworkCore;

/// <summary>Deletes expired claims on <see cref="EntityFrameworkWebhookReplayGuardOptions.PurgeEvery"/>.</summary>
internal sealed partial class WebhookDeliveryPurgeService<TContext>(
    EntityFrameworkWebhookReplayGuard<TContext> guard,
    IOptions<EntityFrameworkWebhookReplayGuardOptions> options,
    TimeProvider time,
    ILogger<WebhookDeliveryPurgeService<TContext>> logger) : BackgroundService
    where TContext : DbContext
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (options.Value.PurgeEvery is not { } every)
        {
            return;
        }

        using var timer = new PeriodicTimer(every, time);
        while (await Tick(timer, stoppingToken).ConfigureAwait(false))
        {
            try
            {
                var deleted = await guard.PurgeExpiredAsync(stoppingToken).ConfigureAwait(false);
                LogPurged(logger, deleted);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                // A failed purge only leaves expired rows for the next one; it must not stop the app.
                LogPurgeFailed(logger, exception);
            }
        }
    }

    private static async Task<bool> Tick(PeriodicTimer timer, CancellationToken stoppingToken)
    {
        try
        {
            return await timer.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // The app is stopping.
            return false;
        }
    }

    [LoggerMessage(EventId = 30, Level = LogLevel.Debug, Message = "Deleted {Count} expired webhook delivery claims.")]
    private static partial void LogPurged(ILogger logger, int count);

    [LoggerMessage(EventId = 31, Level = LogLevel.Warning, Message = "Deleting expired webhook delivery claims failed; the next run tries again.")]
    private static partial void LogPurgeFailed(ILogger logger, Exception exception);
}
