namespace MasonLab.Webhooks.Signatures;

/// <summary>A header-based HMAC-SHA256 scheme described by <see cref="HmacSchemeOptions"/>; GitHub and Shopify are two.</summary>
internal sealed class HmacScheme : IWebhookSignatureScheme
{
    private readonly HmacSchemeOptions _options;

    public HmacScheme(HmacSchemeOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentException.ThrowIfNullOrWhiteSpace(options.SignatureHeader);
        ArgumentNullException.ThrowIfNull(options.SignaturePrefix);
        ArgumentNullException.ThrowIfNull(options.Separator);
        if (options.SignsId && string.IsNullOrWhiteSpace(options.IdHeader))
        {
            throw new ArgumentException("SignsId needs an IdHeader.", nameof(options));
        }

        _options = options;
    }

    public WebhookKey KeyFromSecret(string secret) =>
        _options.SecretIsBase64 ? WebhookKey.FromBase64(secret, _options.SecretPrefix) : WebhookKey.FromText(secret);

    public WebhookVerification Verify(WebhookRequest request, IReadOnlyList<WebhookKey> keys, DateTimeOffset now, TimeSpan tolerance)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(keys);
        if (keys.Count == 0)
        {
            return WebhookVerification.Failed(WebhookFailure.NoKeys);
        }

        if (request.Header(_options.SignatureHeader) is not { } header)
        {
            return WebhookVerification.Failed(WebhookFailure.MissingSignature);
        }

        var id = _options.IdHeader is null ? null : request.Header(_options.IdHeader);
        if (_options.SignsId && id is null)
        {
            return WebhookVerification.Failed(WebhookFailure.MissingId);
        }

        long? seconds = null;
        if (_options.TimestampHeader is not null)
        {
            if (WebhookHmac.Seconds(request.Header(_options.TimestampHeader)) is not { } read)
            {
                return WebhookVerification.Failed(WebhookFailure.MissingTimestamp);
            }

            if (!WebhookHmac.Fresh(read, now, tolerance))
            {
                return WebhookVerification.Failed(WebhookFailure.TimestampOutsideWindow);
            }

            seconds = read;
        }

        if (!header.StartsWith(_options.SignaturePrefix, StringComparison.Ordinal)
            || WebhookHmac.Decode(header[_options.SignaturePrefix.Length..], _options.Encoding) is not { } signature)
        {
            return WebhookVerification.Failed(WebhookFailure.MalformedSignature);
        }

        if (WebhookHmac.Match(keys, Prefix(id, seconds), request.Body.Span, [signature]) < 0)
        {
            return WebhookVerification.Failed(WebhookFailure.SignatureMismatch);
        }

        var signatureText = header[_options.SignaturePrefix.Length..];
        var deliveryId = id ?? (_options.Encoding == SignatureEncoding.Hex ? signatureText.ToLowerInvariant() : signatureText);
        return WebhookVerification.Valid(deliveryId, seconds is { } s ? WebhookHmac.Time(s) : null);
    }

    public IReadOnlyDictionary<string, string> Sign(ReadOnlySpan<byte> body, WebhookKey key, DateTimeOffset timestamp, string? deliveryId = null)
    {
        WebhookHmac.Require(key);
        if (_options.SignsId)
        {
            ArgumentException.ThrowIfNullOrEmpty(deliveryId);
        }

        long? seconds = _options.TimestampHeader is null ? null : timestamp.ToUnixTimeSeconds();
        var signature = WebhookHmac.Compute(key, Prefix(deliveryId, seconds), body);
        var headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            [_options.SignatureHeader] = _options.SignaturePrefix + WebhookHmac.Encode(signature, _options.Encoding),
        };
        if (_options.IdHeader is not null && !string.IsNullOrEmpty(deliveryId))
        {
            headers[_options.IdHeader] = deliveryId;
        }

        if (_options.TimestampHeader is not null)
        {
            headers[_options.TimestampHeader] = WebhookHmac.Text(timestamp);
        }

        return headers;
    }

    private string Prefix(string? id, long? seconds)
    {
        var prefix = _options.SignsId ? id + _options.Separator : "";
        return seconds is { } s ? prefix + s.ToString(System.Globalization.CultureInfo.InvariantCulture) + _options.Separator : prefix;
    }
}
