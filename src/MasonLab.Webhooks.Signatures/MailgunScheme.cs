using System.Text;
using System.Text.Json;

namespace MasonLab.Webhooks.Signatures;

/// <summary>
/// Mailgun: the signature travels in the body, not in headers. JSON webhooks carry
/// <c>{"signature":{"timestamp":…,"token":…,"signature":…}}</c>; legacy form posts carry the fields <c>timestamp</c>,
/// <c>token</c> and <c>signature</c>. The signature is the hex HMAC-SHA256 of <c>timestamp</c> followed by
/// <c>token</c> under the webhook signing key, used as written. The token names the delivery.
/// </summary>
internal sealed class MailgunScheme : IWebhookSignatureScheme
{
    private const string FormContentType = "application/x-www-form-urlencoded";

    public WebhookKey KeyFromSecret(string secret) => WebhookKey.FromText(secret);

    public WebhookVerification Verify(WebhookRequest request, IReadOnlyList<WebhookKey> keys, DateTimeOffset now, TimeSpan tolerance)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(keys);
        if (keys.Count == 0)
        {
            return WebhookVerification.Failed(WebhookFailure.NoKeys);
        }

        var fields = IsForm(request) ? ReadForm(request.Body.Span) : ReadJson(request.Body.Span);
        if (fields.Value is null)
        {
            return WebhookVerification.Failed(WebhookFailure.MissingSignature);
        }

        if (string.IsNullOrEmpty(fields.Token))
        {
            return WebhookVerification.Failed(WebhookFailure.MissingId);
        }

        if (WebhookHmac.Seconds(fields.Timestamp) is not { } seconds)
        {
            return WebhookVerification.Failed(WebhookFailure.MissingTimestamp);
        }

        if (!WebhookHmac.Fresh(seconds, now, tolerance))
        {
            return WebhookVerification.Failed(WebhookFailure.TimestampOutsideWindow);
        }

        if (WebhookHmac.Decode(fields.Value, SignatureEncoding.Hex) is not { } signature)
        {
            return WebhookVerification.Failed(WebhookFailure.MalformedSignature);
        }

        var signed = Encoding.UTF8.GetBytes(fields.Token);
        return WebhookHmac.Match(keys, fields.Timestamp!, signed, [signature]) >= 0
            ? WebhookVerification.Valid(fields.Token, WebhookHmac.Time(seconds))
            : WebhookVerification.Failed(WebhookFailure.SignatureMismatch);
    }

    public IReadOnlyDictionary<string, string> Sign(ReadOnlySpan<byte> body, WebhookKey key, DateTimeOffset timestamp, string? deliveryId = null) =>
        throw new NotSupportedException(
            "Mailgun puts its signature inside the body, so there are no headers to add. Use WebhookSchemes.MailgunSignature to sign a test body.");

    /// <summary>The hex signature Mailgun puts beside <paramref name="timestamp"/> and <paramref name="token"/>.</summary>
    public static string Signature(WebhookKey key, string timestamp, string token)
    {
        ArgumentNullException.ThrowIfNull(key);
        ArgumentException.ThrowIfNullOrEmpty(timestamp);
        ArgumentException.ThrowIfNullOrEmpty(token);
        return WebhookHmac.Encode(WebhookHmac.Compute(key, timestamp, Encoding.UTF8.GetBytes(token)), SignatureEncoding.Hex);
    }

    private static bool IsForm(WebhookRequest request) =>
        request.Header("Content-Type") is { } type && type.StartsWith(FormContentType, StringComparison.OrdinalIgnoreCase);

    private static Fields ReadJson(ReadOnlySpan<byte> body)
    {
        try
        {
            var reader = new Utf8JsonReader(body, new JsonReaderOptions { CommentHandling = JsonCommentHandling.Skip });
            if (!reader.Read() || reader.TokenType != JsonTokenType.StartObject)
            {
                return default;
            }

            while (reader.Read() && reader.TokenType == JsonTokenType.PropertyName)
            {
                var isSignature = reader.ValueTextEquals("signature"u8);
                reader.Read();
                if (isSignature && reader.TokenType == JsonTokenType.StartObject)
                {
                    return ReadSignatureObject(ref reader);
                }

                reader.Skip();
            }
        }
        catch (JsonException)
        {
            // A body that is not JSON has no signature to read.
        }

        return default;
    }

    private static Fields ReadSignatureObject(ref Utf8JsonReader reader)
    {
        string? timestamp = null;
        string? token = null;
        string? signature = null;
        while (reader.Read() && reader.TokenType == JsonTokenType.PropertyName)
        {
            var name = reader.GetString();
            reader.Read();
            var value = reader.TokenType switch
            {
                JsonTokenType.String => reader.GetString(),
                JsonTokenType.Number => Encoding.UTF8.GetString(reader.ValueSpan),
                _ => null,
            };
            reader.Skip();
            switch (name)
            {
                case "timestamp":
                    timestamp = value;
                    break;
                case "token":
                    token = value;
                    break;
                case "signature":
                    signature = value;
                    break;
            }
        }

        return new Fields(timestamp, token, signature);
    }

    private static Fields ReadForm(ReadOnlySpan<byte> body)
    {
        string? timestamp = null;
        string? token = null;
        string? signature = null;
        foreach (var pair in Encoding.UTF8.GetString(body).Split('&'))
        {
            var equals = pair.IndexOf('=', StringComparison.Ordinal);
            if (equals <= 0)
            {
                continue;
            }

            var value = Uri.UnescapeDataString(pair[(equals + 1)..].Replace('+', ' '));
            switch (Uri.UnescapeDataString(pair[..equals]))
            {
                case "timestamp":
                    timestamp = value;
                    break;
                case "token":
                    token = value;
                    break;
                case "signature":
                    signature = value;
                    break;
            }
        }

        return new Fields(timestamp, token, signature);
    }

    private readonly record struct Fields(string? Timestamp, string? Token, string? Value);
}
