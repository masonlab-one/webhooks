namespace MasonLab.Webhooks.Signatures;

/// <summary>How an HMAC is written in a header.</summary>
public enum SignatureEncoding
{
    /// <summary>Lower-case hexadecimal; upper case is accepted when verifying.</summary>
    Hex = 0,

    /// <summary>Standard base64 with padding.</summary>
    Base64 = 1,
}
