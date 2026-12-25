namespace MasonLab.Webhooks.Signatures;

/// <summary>
/// Slack: <c>X-Slack-Signature: v0=…</c>, the hex HMAC-SHA256 of <c>v0:timestamp:body</c>, with the timestamp in
/// <c>X-Slack-Request-Timestamp</c> and the signing secret as written.
/// </summary>
internal sealed class SlackScheme : IWebhookSignatureScheme
{
    public const string SignatureHeader = "X-Slack-Signature";
    public const string TimestampHeader = "X-Slack-Request-Timestamp";
    private const string Version = "v0=";

    public WebhookKey KeyFromSecret(string secret) => WebhookKey.FromText(secret);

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

        if (WebhookHmac.Seconds(request.Header(TimestampHeader)) is not { } seconds)
        {
            return WebhookVerification.Failed(WebhookFailure.MissingTimestamp);
        }

        if (!WebhookHmac.Fresh(seconds, now, tolerance))
        {
            return WebhookVerification.Failed(WebhookFailure.TimestampOutsideWindow);
        }

        if (!header.StartsWith(Version, StringComparison.Ordinal)
            || WebhookHmac.Decode(header[Version.Length..], SignatureEncoding.Hex) is not { } signature)
        {
            return WebhookVerification.Failed(WebhookFailure.MalformedSignature);
        }

        return WebhookHmac.Match(keys, $"v0:{seconds}:", request.Body.Span, [signature]) >= 0
            ? WebhookVerification.Valid(header[Version.Length..].ToLowerInvariant(), WebhookHmac.Time(seconds))
            : WebhookVerification.Failed(WebhookFailure.SignatureMismatch);
    }

    public IReadOnlyDictionary<string, string> Sign(ReadOnlySpan<byte> body, WebhookKey key, DateTimeOffset timestamp, string? deliveryId = null)
    {
        WebhookHmac.Require(key);
        var seconds = WebhookHmac.Text(timestamp);
        var signature = WebhookHmac.Compute(key, $"v0:{seconds}:", body);
        return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            [TimestampHeader] = seconds,
            [SignatureHeader] = Version + WebhookHmac.Encode(signature, SignatureEncoding.Hex),
        };
    }
}
