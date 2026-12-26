namespace MasonLab.Webhooks.Signatures.EntityFrameworkCore;

/// <summary>Settings for <see cref="EntityFrameworkWebhookReplayGuard{TContext}"/>.</summary>
public sealed class EntityFrameworkWebhookReplayGuardOptions
{
    /// <summary>
    /// How often a background service deletes expired claims. Default one hour; <see langword="null"/> turns the service
    /// off, for apps that call <see cref="EntityFrameworkWebhookReplayGuard{TContext}.PurgeExpiredAsync"/> from their own
    /// job runner.
    /// </summary>
    public TimeSpan? PurgeEvery { get; set; } = TimeSpan.FromHours(1);
}
