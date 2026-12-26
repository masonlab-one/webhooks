namespace MasonLab.Webhooks.Signatures;

/// <summary>What a scheme needs from a delivery: its headers and the raw body, exactly as received.</summary>
public sealed class WebhookRequest
{
    private readonly Dictionary<string, string> _headers;

    /// <summary>Creates a request from headers and the raw body.</summary>
    /// <param name="headers">The headers; names are matched case-insensitively, and repeated values joined with commas.</param>
    /// <param name="body">The body bytes, before any parsing.</param>
    public WebhookRequest(IEnumerable<KeyValuePair<string, string>> headers, ReadOnlyMemory<byte> body)
    {
        ArgumentNullException.ThrowIfNull(headers);
        _headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (name, value) in headers)
        {
            _headers[name] = _headers.TryGetValue(name, out var earlier) ? earlier + "," + value : value;
        }

        Body = body;
    }

    /// <summary>The raw body.</summary>
    public ReadOnlyMemory<byte> Body { get; }

    /// <summary>The value of header <paramref name="name"/>, or <see langword="null"/>.</summary>
    /// <param name="name">The header name, in any case.</param>
    /// <returns>The value, trimmed; <see langword="null"/> when absent or blank.</returns>
    public string? Header(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        return _headers.TryGetValue(name, out var value) && !string.IsNullOrWhiteSpace(value) ? value.Trim() : null;
    }
}
