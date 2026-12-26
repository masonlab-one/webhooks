namespace MasonLab.Webhooks.Signatures;

/// <summary>The outcome of checking one delivery.</summary>
public sealed record WebhookVerification
{
    private WebhookVerification(WebhookFailure? failure, string? deliveryId, DateTimeOffset? timestamp)
    {
        Failure = failure;
        DeliveryId = deliveryId;
        Timestamp = timestamp;
    }

    /// <summary>Whether the delivery is signed by one of the keys and fresh.</summary>
    public bool IsValid => Failure is null;

    /// <summary>Why it failed; <see langword="null"/> when it verified.</summary>
    public WebhookFailure? Failure { get; }

    /// <summary>
    /// The id that names this delivery, for replay checks and idempotency: the provider's delivery id where it sends
    /// one, otherwise the signature itself. <see langword="null"/> when it failed.
    /// </summary>
    public string? DeliveryId { get; }

    /// <summary>When the provider says it signed the delivery; <see langword="null"/> when the scheme has no timestamp.</summary>
    public DateTimeOffset? Timestamp { get; }

    /// <summary>A delivery that verified.</summary>
    /// <param name="deliveryId">The id that names it.</param>
    /// <param name="timestamp">The signed timestamp, if the scheme has one.</param>
    /// <returns>The outcome.</returns>
    public static WebhookVerification Valid(string deliveryId, DateTimeOffset? timestamp)
    {
        ArgumentException.ThrowIfNullOrEmpty(deliveryId);
        return new(null, deliveryId, timestamp);
    }

    /// <summary>A delivery that failed.</summary>
    /// <param name="failure">Why.</param>
    /// <returns>The outcome.</returns>
    public static WebhookVerification Failed(WebhookFailure failure) => new(failure, null, null);
}
