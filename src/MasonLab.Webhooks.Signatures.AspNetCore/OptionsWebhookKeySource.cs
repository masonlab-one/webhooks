using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;

namespace MasonLab.Webhooks.Signatures.AspNetCore;

/// <summary>The default key source: the secrets given to <see cref="WebhookSignaturesOptions.Add"/>.</summary>
internal sealed class OptionsWebhookKeySource(IOptions<WebhookSignaturesOptions> options) : IWebhookKeySource
{
    public ValueTask<IReadOnlyList<WebhookKey>> GetKeysAsync(
        string name, IWebhookSignatureScheme scheme, HttpContext context, CancellationToken cancellationToken) =>
        ValueTask.FromResult(options.Value.Registrations.TryGetValue(name, out var registration) ? registration.Keys : []);
}
