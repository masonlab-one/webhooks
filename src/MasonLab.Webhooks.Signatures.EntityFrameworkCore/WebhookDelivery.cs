namespace MasonLab.Webhooks.Signatures.EntityFrameworkCore;

/// <summary>
/// One claimed webhook delivery: a row whose key is the registration name and the delivery id, so a second claim of
/// the same delivery fails on the database's unique key. Map it with <c>modelBuilder.AddWebhookDeliveries()</c>.
/// </summary>
public sealed class WebhookDelivery
{
    /// <summary>The longest registration name the table holds.</summary>
    public const int MaxNameLength = 100;

    /// <summary>The longest delivery id stored as sent; longer ids are stored as their SHA-256.</summary>
    public const int MaxDeliveryIdLength = 200;

    /// <summary>The length of <see cref="Token"/>.</summary>
    public const int TokenLength = 32;

    /// <summary>The registration name, so ids of different providers never clash.</summary>
    public required string Name { get; init; }

    /// <summary>The provider's delivery id, or <c>sha256:</c> and its hash when it is longer than <see cref="MaxDeliveryIdLength"/>.</summary>
    public required string DeliveryId { get; init; }

    /// <summary>A random value for this claim, so a release removes only the claim it made.</summary>
    public required string Token { get; init; }

    /// <summary>When the claim expires, in UTC; after that the same delivery can be claimed again.</summary>
    public required DateTime ExpiresAt { get; init; }
}
