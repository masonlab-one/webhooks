using System.Diagnostics.CodeAnalysis;
using System.Text;

namespace MasonLab.Webhooks.Signatures;

/// <summary>
/// The raw bytes of an HMAC key. Providers write secrets differently, so make keys with
/// <see cref="IWebhookSignatureScheme.KeyFromSecret"/> or the factory that matches the provider's docs.
/// </summary>
public sealed class WebhookKey
{
    private readonly byte[] _bytes;

    private WebhookKey(byte[] bytes) => _bytes = bytes;

    /// <summary>The key bytes, for the HMAC.</summary>
    public ReadOnlySpan<byte> Bytes => _bytes;

    /// <summary>The UTF-8 bytes of <paramref name="secret"/> as written (Stripe, GitHub, Shopify, Slack).</summary>
    /// <param name="secret">The secret as the provider shows it.</param>
    /// <returns>The key.</returns>
    public static WebhookKey FromText(string secret)
    {
        ArgumentException.ThrowIfNullOrEmpty(secret);
        return new WebhookKey(Encoding.UTF8.GetBytes(secret));
    }

    /// <summary>The base64-decoded bytes of <paramref name="secret"/>, after an optional prefix such as <c>whsec_</c>.</summary>
    /// <param name="secret">The secret as the provider shows it.</param>
    /// <param name="prefix">A prefix to drop first when present, or <see langword="null"/>.</param>
    /// <returns>The key.</returns>
    /// <exception cref="FormatException">The rest is not base64.</exception>
    public static WebhookKey FromBase64(string secret, string? prefix = null)
    {
        ArgumentException.ThrowIfNullOrEmpty(secret);
        var encoded = prefix is not null && secret.StartsWith(prefix, StringComparison.Ordinal) ? secret[prefix.Length..] : secret;
        var bytes = Convert.FromBase64String(encoded);
        return bytes.Length == 0 ? throw new FormatException("The secret holds no key bytes.") : new WebhookKey(bytes);
    }

    /// <summary>
    /// Like <see cref="FromBase64"/>, but returns <see langword="false"/> instead of throwing when the rest is not
    /// base64. Useful when a secret may be written either way, such as during a provider's change of secret format.
    /// </summary>
    /// <param name="secret">The secret as the provider shows it.</param>
    /// <param name="prefix">A prefix to drop first when present, or <see langword="null"/>.</param>
    /// <param name="key">The key, when the secret decodes to at least one byte.</param>
    /// <returns>Whether <paramref name="key"/> was made.</returns>
    public static bool TryFromBase64(string? secret, string? prefix, [NotNullWhen(true)] out WebhookKey? key)
    {
        key = null;
        if (string.IsNullOrEmpty(secret))
        {
            return false;
        }

        var encoded = prefix is not null && secret.StartsWith(prefix, StringComparison.Ordinal) ? secret[prefix.Length..] : secret;
        var buffer = new byte[encoded.Length];
        if (!Convert.TryFromBase64String(encoded, buffer, out var written) || written == 0)
        {
            return false;
        }

        key = new WebhookKey(buffer[..written]);
        return true;
    }

    /// <summary>A key from bytes you already hold, such as one from a key vault.</summary>
    /// <param name="bytes">The key bytes; copied.</param>
    /// <returns>The key.</returns>
    public static WebhookKey FromBytes(ReadOnlySpan<byte> bytes) =>
        bytes.IsEmpty ? throw new ArgumentException("A key needs at least one byte.", nameof(bytes)) : new WebhookKey(bytes.ToArray());

    /// <summary>Never shows the key.</summary>
    /// <returns>A fixed text.</returns>
    public override string ToString() => "WebhookKey(****)";
}
