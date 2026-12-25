namespace MasonLab.Webhooks.Signatures;

/// <summary>
/// One provider's way of signing webhooks: what is signed, where the signature sits and how secrets are written. The
/// built-in schemes are in <see cref="WebhookSchemes"/>; implement this for a provider that is not there.
/// </summary>
public interface IWebhookSignatureScheme
{
    /// <summary>The key a secret stands for, as this provider writes its secrets.</summary>
    /// <param name="secret">The secret as the provider's dashboard shows it.</param>
    /// <returns>The key.</returns>
    WebhookKey KeyFromSecret(string secret);

    /// <summary>Checks a delivery against any of <paramref name="keys"/>, in constant time.</summary>
    /// <param name="request">The headers and raw body.</param>
    /// <param name="keys">The keys that may have signed it: the current one, then any previous one during a rotation.</param>
    /// <param name="now">The current time.</param>
    /// <param name="tolerance">How far the signed timestamp may be from <paramref name="now"/>; ignored by schemes without one.</param>
    /// <returns>The outcome.</returns>
    WebhookVerification Verify(WebhookRequest request, IReadOnlyList<WebhookKey> keys, DateTimeOffset now, TimeSpan tolerance);

    /// <summary>The headers that sign <paramref name="body"/>, for sending webhooks or for tests.</summary>
    /// <param name="body">The body to send, byte for byte.</param>
    /// <param name="key">The key to sign with.</param>
    /// <param name="timestamp">The time to sign; ignored by schemes without a timestamp.</param>
    /// <param name="deliveryId">The delivery id; required by schemes that sign one, ignored by the rest.</param>
    /// <returns>The headers to add to the request.</returns>
    IReadOnlyDictionary<string, string> Sign(ReadOnlySpan<byte> body, WebhookKey key, DateTimeOffset timestamp, string? deliveryId = null);
}
