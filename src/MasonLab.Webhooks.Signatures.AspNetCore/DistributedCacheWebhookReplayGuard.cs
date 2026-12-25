using Microsoft.Extensions.Caching.Distributed;

namespace MasonLab.Webhooks.Signatures.AspNetCore;

/// <summary>
/// The default replay guard, on <see cref="IDistributedCache"/>. A read then a write, so two instances receiving the
/// same delivery at the same moment can both accept it; use an atomic store if that matters.
/// </summary>
internal sealed class DistributedCacheWebhookReplayGuard(IDistributedCache cache) : IWebhookReplayGuard
{
    private static readonly byte[] Seen = [1];

    public async ValueTask<bool> TryClaimAsync(string name, string deliveryId, TimeSpan keepFor, CancellationToken cancellationToken)
    {
        var key = Key(name, deliveryId);
        if (await cache.GetAsync(key, cancellationToken).ConfigureAwait(false) is not null)
        {
            return false;
        }

        await cache.SetAsync(key, Seen, new DistributedCacheEntryOptions { AbsoluteExpirationRelativeToNow = keepFor }, cancellationToken)
            .ConfigureAwait(false);
        return true;
    }

    public async ValueTask ReleaseAsync(string name, string deliveryId, CancellationToken cancellationToken) =>
        await cache.RemoveAsync(Key(name, deliveryId), cancellationToken).ConfigureAwait(false);

    private static string Key(string name, string deliveryId) => $"masonlab-webhooks:{name}:{deliveryId}";
}
