using MasonLab.Webhooks.Signatures.EntityFrameworkCore;

namespace Microsoft.EntityFrameworkCore;

/// <summary>Maps the table the EF Core replay guard claims deliveries in.</summary>
public static class WebhookDeliveryModelBuilderExtensions
{
    /// <summary>
    /// Maps <see cref="WebhookDelivery"/> with its key on the registration name and the delivery id, and an index on
    /// the expiry for the purge. Call it from <c>OnModelCreating</c>, then add a migration.
    /// </summary>
    /// <param name="modelBuilder">The model builder.</param>
    /// <param name="table">The table name. Default <c>WebhookDeliveries</c>; a naming convention you use still applies to the columns.</param>
    /// <param name="schema">The schema, or <see langword="null"/> for the default one.</param>
    /// <returns>The model builder.</returns>
    public static ModelBuilder AddWebhookDeliveries(this ModelBuilder modelBuilder, string table = "WebhookDeliveries", string? schema = null)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);
        ArgumentException.ThrowIfNullOrEmpty(table);
        modelBuilder.Entity<WebhookDelivery>(entity =>
        {
            entity.ToTable(table, schema);
            entity.HasKey(delivery => new { delivery.Name, delivery.DeliveryId });
            entity.Property(delivery => delivery.Name).HasMaxLength(WebhookDelivery.MaxNameLength).IsUnicode(false);
            entity.Property(delivery => delivery.DeliveryId).HasMaxLength(WebhookDelivery.MaxDeliveryIdLength).IsUnicode(false);
            entity.Property(delivery => delivery.Token).HasMaxLength(WebhookDelivery.TokenLength).IsFixedLength().IsUnicode(false);
            entity.HasIndex(delivery => delivery.ExpiresAt);
        });
        return modelBuilder;
    }
}
