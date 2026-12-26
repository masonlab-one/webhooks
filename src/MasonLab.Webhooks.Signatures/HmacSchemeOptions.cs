namespace MasonLab.Webhooks.Signatures;

/// <summary>
/// Describes a header-based HMAC-SHA256 scheme, for your own services or a provider without a built-in scheme. The
/// signed content is the delivery id (when <see cref="SignsId"/>), then the timestamp (when
/// <see cref="TimestampHeader"/> is set), each followed by <see cref="Separator"/>, then the raw body.
/// </summary>
public sealed record HmacSchemeOptions
{
    /// <summary>The header that carries the signature, such as <c>X-Signature</c>. Required.</summary>
    public required string SignatureHeader { get; init; }

    /// <summary>How the signature is written. Default <see cref="SignatureEncoding.Hex"/>.</summary>
    public SignatureEncoding Encoding { get; init; } = SignatureEncoding.Hex;

    /// <summary>Text before the signature in its header, such as <c>sha256=</c>. Default none.</summary>
    public string SignaturePrefix { get; init; } = "";

    /// <summary>The header with a unique delivery id, used against replays. Default none.</summary>
    public string? IdHeader { get; init; }

    /// <summary>Whether the delivery id is part of the signed content; needs <see cref="IdHeader"/>.</summary>
    public bool SignsId { get; init; }

    /// <summary>The header with the signing time in Unix seconds; when set, it is signed and its window checked.</summary>
    public string? TimestampHeader { get; init; }

    /// <summary>What follows the id and the timestamp in the signed content. Default <c>.</c>.</summary>
    public string Separator { get; init; } = ".";

    /// <summary>Whether secrets are base64 (after <see cref="SecretPrefix"/>) rather than used as UTF-8 text.</summary>
    public bool SecretIsBase64 { get; init; }

    /// <summary>A prefix to drop from base64 secrets, such as <c>whsec_</c>.</summary>
    public string? SecretPrefix { get; init; }
}
