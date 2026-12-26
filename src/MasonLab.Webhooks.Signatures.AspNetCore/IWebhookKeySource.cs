using Microsoft.AspNetCore.Http;

namespace MasonLab.Webhooks.Signatures.AspNetCore;

/// <summary>
/// Where the keys for a registration come from. The default reads the secrets given to
/// <see cref="WebhookSignaturesOptions"/>; replace it for per-tenant secrets, for example read from the route.
/// </summary>
public interface IWebhookKeySource
{
    /// <summary>The keys that may have signed a delivery to registration <paramref name="name"/>.</summary>
    /// <param name="name">The registration name.</param>
    /// <param name="scheme">The registration's scheme, which turns secrets into keys.</param>
    /// <param name="context">The request, for tenant or route values.</param>
    /// <param name="cancellationToken">Cancels the lookup.</param>
    /// <returns>The keys; empty when there are none, which refuses the delivery.</returns>
    ValueTask<IReadOnlyList<WebhookKey>> GetKeysAsync(
        string name, IWebhookSignatureScheme scheme, HttpContext context, CancellationToken cancellationToken);
}
