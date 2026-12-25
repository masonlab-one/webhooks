namespace MasonLab.Webhooks.Signatures;

/// <summary>
/// Standard Webhooks (standardwebhooks.com), used by Polar, Svix, Resend and others: <c>webhook-id</c>,
/// <c>webhook-timestamp</c> and <c>webhook-signature</c> headers, base64 HMAC-SHA256 of <c>id.timestamp.body</c>,
/// secrets written as <c>whsec_</c> plus base64. Only symmetric <c>v1</c> signatures are checked.
/// </summary>
internal sealed class StandardWebhooksScheme : IWebhookSignatureScheme
{
    public const string IdHeader = "webhook-id";
    public const string TimestampHeader = "webhook-timestamp";
    public const string SignatureHeader = "webhook-signature";
    private const string Version = "v1,";

    public WebhookKey KeyFromSecret(string secret) => WebhookKey.FromBase64(secret, "whsec_");

    public WebhookVerification Verify(WebhookRequest request, IReadOnlyList<WebhookKey> keys, DateTimeOffset now, TimeSpan tolerance)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(keys);
        if (keys.Count == 0)
        {
            return WebhookVerification.Failed(WebhookFailure.NoKeys);
        }

        if (request.Header(SignatureHeader) is not { } header)
        {
            return WebhookVerification.Failed(WebhookFailure.MissingSignature);
        }

        if (request.Header(IdHeader) is not { } id)
        {
            return WebhookVerification.Failed(WebhookFailure.MissingId);
        }

        if (WebhookHmac.Seconds(request.Header(TimestampHeader)) is not { } seconds)
        {
            return WebhookVerification.Failed(WebhookFailure.MissingTimestamp);
        }

        if (!WebhookHmac.Fresh(seconds, now, tolerance))
        {
            return WebhookVerification.Failed(WebhookFailure.TimestampOutsideWindow);
        }

        // Space-separated entries; during a sender's key rotation there are several. Other versions are skipped.
        var candidates = header.Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Where(entry => entry.StartsWith(Version, StringComparison.Ordinal))
            .Select(entry => WebhookHmac.Decode(entry[Version.Length..], SignatureEncoding.Base64))
            .OfType<byte[]>()
            .ToList();
        if (candidates.Count == 0)
        {
            return WebhookVerification.Failed(WebhookFailure.MalformedSignature);
        }

        return WebhookHmac.Match(keys, $"{id}.{seconds}.", request.Body.Span, candidates) >= 0
            ? WebhookVerification.Valid(id, WebhookHmac.Time(seconds))
            : WebhookVerification.Failed(WebhookFailure.SignatureMismatch);
    }

    public IReadOnlyDictionary<string, string> Sign(ReadOnlySpan<byte> body, WebhookKey key, DateTimeOffset timestamp, string? deliveryId = null)
    {
        WebhookHmac.Require(key);
        ArgumentException.ThrowIfNullOrEmpty(deliveryId);
        var seconds = WebhookHmac.Text(timestamp);
        var signature = WebhookHmac.Compute(key, $"{deliveryId}.{seconds}.", body);
        return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            [IdHeader] = deliveryId,
            [TimestampHeader] = seconds,
            [SignatureHeader] = Version + WebhookHmac.Encode(signature, SignatureEncoding.Base64),
        };
    }
}
