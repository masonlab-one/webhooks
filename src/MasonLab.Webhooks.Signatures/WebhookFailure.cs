namespace MasonLab.Webhooks.Signatures;

/// <summary>Why a webhook delivery did not verify.</summary>
public enum WebhookFailure
{
    /// <summary>No key to verify with: none configured, or none that the scheme could use.</summary>
    NoKeys = 0,

    /// <summary>The signature header, or the signature inside the body, is missing.</summary>
    MissingSignature = 1,

    /// <summary>The signature is there but cannot be read: wrong prefix, version or encoding.</summary>
    MalformedSignature = 2,

    /// <summary>The scheme needs a delivery id and the request has none.</summary>
    MissingId = 3,

    /// <summary>The scheme needs a timestamp and the request has none, or it is not a number.</summary>
    MissingTimestamp = 4,

    /// <summary>The timestamp is further from now than the tolerance: a replay or a badly wrong clock.</summary>
    TimestampOutsideWindow = 5,

    /// <summary>No signature matches any key: a wrong secret, or a body changed on the way.</summary>
    SignatureMismatch = 6,

    /// <summary>The same delivery was already accepted inside the tolerance window.</summary>
    Replayed = 7,

    /// <summary>The body is larger than the configured limit.</summary>
    BodyTooLarge = 8,
}
