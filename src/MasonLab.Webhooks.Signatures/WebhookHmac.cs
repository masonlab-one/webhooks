using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace MasonLab.Webhooks.Signatures;

/// <summary>The HMAC-SHA256 work every scheme shares: hashing, decoding, constant-time comparison, time windows.</summary>
internal static class WebhookHmac
{
    /// <summary>The length of an HMAC-SHA256.</summary>
    public const int Length = 32;

    /// <summary>The HMAC of <paramref name="prefix"/> (ASCII) followed by <paramref name="body"/>.</summary>
    public static byte[] Compute(WebhookKey key, string prefix, ReadOnlySpan<byte> body)
    {
        using var hmac = IncrementalHash.CreateHMAC(HashAlgorithmName.SHA256, key.Bytes);
        if (prefix.Length > 0)
        {
            hmac.AppendData(Encoding.UTF8.GetBytes(prefix));
        }

        hmac.AppendData(body);
        return hmac.GetHashAndReset();
    }

    /// <summary>
    /// The first of <paramref name="candidates"/> that one of <paramref name="keys"/> produced over the signed content,
    /// or -1. Every comparison runs in constant time.
    /// </summary>
    public static int Match(IReadOnlyList<WebhookKey> keys, string prefix, ReadOnlySpan<byte> body, IReadOnlyList<byte[]> candidates)
    {
        foreach (var key in keys)
        {
            var expected = Compute(key, prefix, body);
            for (var i = 0; i < candidates.Count; i++)
            {
                if (CryptographicOperations.FixedTimeEquals(expected, candidates[i]))
                {
                    return i;
                }
            }
        }

        return -1;
    }

    /// <summary>Decodes a signature written in <paramref name="encoding"/>; <see langword="null"/> unless it is 32 bytes.</summary>
    public static byte[]? Decode(string? text, SignatureEncoding encoding)
    {
        if (string.IsNullOrEmpty(text))
        {
            return null;
        }

        if (encoding == SignatureEncoding.Base64)
        {
            var buffer = new byte[Length + 2];
            return Convert.TryFromBase64String(text, buffer, out var written) && written == Length ? buffer[..Length] : null;
        }

        if (text.Length != Length * 2)
        {
            return null;
        }

        try
        {
            return Convert.FromHexString(text);
        }
        catch (FormatException)
        {
            return null;
        }
    }

    /// <summary>Writes a signature in <paramref name="encoding"/>.</summary>
    public static string Encode(byte[] signature, SignatureEncoding encoding) =>
        encoding == SignatureEncoding.Base64 ? Convert.ToBase64String(signature) : Convert.ToHexStringLower(signature);

    /// <summary>Reads Unix seconds; <see langword="null"/> unless it is a plain non-negative number.</summary>
    public static long? Seconds(string? text) =>
        long.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var seconds) ? seconds : null;

    /// <summary>Whether <paramref name="seconds"/> is within <paramref name="tolerance"/> of <paramref name="now"/>.</summary>
    public static bool Fresh(long seconds, DateTimeOffset now, TimeSpan tolerance) =>
        Math.Abs((double)now.ToUnixTimeSeconds() - seconds) <= tolerance.TotalSeconds;

    /// <summary>Unix seconds as invariant text.</summary>
    public static string Text(DateTimeOffset timestamp) =>
        timestamp.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture);

    /// <summary>The time Unix <paramref name="seconds"/> stands for.</summary>
    public static DateTimeOffset Time(long seconds) => DateTimeOffset.FromUnixTimeSeconds(seconds);

    /// <summary>Throws when no key is given to sign with.</summary>
    public static void Require(WebhookKey key) => ArgumentNullException.ThrowIfNull(key);
}
