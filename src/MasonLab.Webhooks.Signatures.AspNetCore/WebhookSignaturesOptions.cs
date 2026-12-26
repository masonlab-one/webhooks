namespace MasonLab.Webhooks.Signatures.AspNetCore;

/// <summary>The named webhook receivers and the limits that apply to all of them.</summary>
public sealed class WebhookSignaturesOptions
{
    private readonly Dictionary<string, WebhookRegistration> _registrations = new(StringComparer.Ordinal);

    /// <summary>How far a signed timestamp may be from now. Default 5 minutes, as most providers advise.</summary>
    public TimeSpan Tolerance { get; set; } = TimeSpan.FromMinutes(5);

    /// <summary>The largest body read for verification; a larger one gets 413. Default 1 MiB.</summary>
    public long MaxBodyBytes { get; set; } = 1024 * 1024;

    /// <summary>
    /// Whether an accepted delivery id is refused when it comes again within twice <see cref="Tolerance"/>. Default
    /// <see langword="true"/>. A claim is released when the handler throws or answers 5xx, so provider retries pass.
    /// </summary>
    public bool RejectReplays { get; set; } = true;

    internal IReadOnlyDictionary<string, WebhookRegistration> Registrations => _registrations;

    /// <summary>Adds a receiver whose secret is known at start-up, with an optional previous secret during a rotation.</summary>
    /// <param name="name">The name endpoints refer to, such as <c>polar</c>.</param>
    /// <param name="scheme">The provider's scheme, from <see cref="WebhookSchemes"/>.</param>
    /// <param name="secret">The current secret, as the provider shows it.</param>
    /// <param name="previousSecret">The secret before the last rotation, or <see langword="null"/>.</param>
    /// <returns>These options, for chaining.</returns>
    public WebhookSignaturesOptions Add(string name, IWebhookSignatureScheme scheme, string secret, string? previousSecret = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(scheme);
        ArgumentException.ThrowIfNullOrWhiteSpace(secret);
        List<WebhookKey> keys = [scheme.KeyFromSecret(secret)];
        if (!string.IsNullOrWhiteSpace(previousSecret))
        {
            keys.Add(scheme.KeyFromSecret(previousSecret));
        }

        _registrations[name] = new WebhookRegistration(scheme, keys);
        return this;
    }

    /// <summary>Adds a receiver whose keys come from <see cref="IWebhookKeySource"/>, such as one secret per tenant.</summary>
    /// <param name="name">The name endpoints refer to.</param>
    /// <param name="scheme">The provider's scheme.</param>
    /// <returns>These options, for chaining.</returns>
    public WebhookSignaturesOptions AddWithKeySource(string name, IWebhookSignatureScheme scheme)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(scheme);
        _registrations[name] = new WebhookRegistration(scheme, []);
        return this;
    }
}
