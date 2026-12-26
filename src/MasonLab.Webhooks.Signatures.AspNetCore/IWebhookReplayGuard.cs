namespace MasonLab.Webhooks.Signatures.AspNetCore;

/// <summary>
/// Remembers accepted deliveries so the same one is refused while its signature is still fresh. The default keeps ids
/// in <c>IDistributedCache</c>; replace it with an atomic store (Redis <c>SET NX</c>, a unique database row) when
/// several instances receive webhooks at once.
/// </summary>
public interface IWebhookReplayGuard
{
    /// <summary>Claims a delivery id; <see langword="false"/> when it was already claimed and not released.</summary>
    /// <param name="name">The registration name, so ids of different providers never clash.</param>
    /// <param name="deliveryId">The id from <see cref="WebhookVerification.DeliveryId"/>.</param>
    /// <param name="keepFor">How long to remember it.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns><see langword="true"/> when this is the first time.</returns>
    ValueTask<bool> TryClaimAsync(string name, string deliveryId, TimeSpan keepFor, CancellationToken cancellationToken);

    /// <summary>Forgets a claim, so the provider's retry is accepted after the handler failed.</summary>
    /// <param name="name">The registration name.</param>
    /// <param name="deliveryId">The id that was claimed.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>A task that completes when the claim is gone.</returns>
    ValueTask ReleaseAsync(string name, string deliveryId, CancellationToken cancellationToken);
}
