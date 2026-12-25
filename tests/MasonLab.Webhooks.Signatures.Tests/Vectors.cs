using System.Security.Cryptography;
using System.Text;

namespace MasonLab.Webhooks.Signatures.Tests;

// Helpers that build deliveries without the code under test, so a bug cannot sign and verify itself.
internal static class Vectors
{
    public static readonly DateTimeOffset Now = DateTimeOffset.FromUnixTimeSeconds(1_766_656_800);

    public static byte[] Utf8(string text) => Encoding.UTF8.GetBytes(text);

    public static byte[] Hmac(byte[] key, string content) => HMACSHA256.HashData(key, Utf8(content));

    public static string Hex(byte[] bytes) => Convert.ToHexStringLower(bytes);

    public static WebhookRequest Request(string body, params (string Name, string Value)[] headers) =>
        new(headers.Select(header => KeyValuePair.Create(header.Name, header.Value)), Utf8(body));
}
