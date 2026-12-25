namespace MasonLab.Webhooks.Signatures;

/// <summary>
/// Stripe: <c>Stripe-Signature: t=…,v1=…</c>, where each <c>v1</c> is the hex HMAC-SHA256 of <c>t.body</c> under the
/// endpoint secret as written (<c>whsec_…</c>). Several <c>v1</c> entries appear while Stripe rolls a secret.
/// </summary>
internal sealed class StripeScheme : IWebhookSignatureScheme
{
    public const string SignatureHeader = "Stripe-Signature";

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

        long? seconds = null;
        var texts = new List<string>();
        foreach (var part in header.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (part.StartsWith("t=", StringComparison.Ordinal))
            {
                seconds = WebhookHmac.Seconds(part[2..]);
            }
            else if (part.StartsWith("v1=", StringComparison.Ordinal))
            {
                texts.Add(part[3..]);
            }
        }

        if (seconds is not { } t)
        {
            return WebhookVerification.Failed(WebhookFailure.MissingTimestamp);
        }

        if (!WebhookHmac.Fresh(t, now, tolerance))
        {
            return WebhookVerification.Failed(WebhookFailure.TimestampOutsideWindow);
        }

        var readable = texts.Where(text => WebhookHmac.Decode(text, SignatureEncoding.Hex) is not null).ToList();
        if (readable.Count == 0)
        {
            return WebhookVerification.Failed(WebhookFailure.MalformedSignature);
        }

        var candidates = readable.Select(text => WebhookHmac.Decode(text, SignatureEncoding.Hex)!).ToList();
        var match = WebhookHmac.Match(keys, $"{t}.", request.Body.Span, candidates);
        return match >= 0
            ? WebhookVerification.Valid(readable[match].ToLowerInvariant(), WebhookHmac.Time(t))
            : WebhookVerification.Failed(WebhookFailure.SignatureMismatch);
    }

    public IReadOnlyDictionary<string, string> Sign(ReadOnlySpan<byte> body, WebhookKey key, DateTimeOffset timestamp, string? deliveryId = null)
    {
        WebhookHmac.Require(key);
        var seconds = WebhookHmac.Text(timestamp);
        var signature = WebhookHmac.Compute(key, seconds + ".", body);
        return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            [SignatureHeader] = $"t={seconds},v1={WebhookHmac.Encode(signature, SignatureEncoding.Hex)}",
        };
    }
}
