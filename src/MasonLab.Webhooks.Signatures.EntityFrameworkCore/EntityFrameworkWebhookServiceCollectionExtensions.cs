using MasonLab.Webhooks.Signatures.AspNetCore;
using MasonLab.Webhooks.Signatures.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;

namespace Microsoft.Extensions.DependencyInjection;

/// <summary>Registers the EF Core replay guard.</summary>
public static class EntityFrameworkWebhookServiceCollectionExtensions
{
    /// <summary>
    /// Replaces the default replay guard with <see cref="EntityFrameworkWebhookReplayGuard{TContext}"/>, which claims
    /// deliveries in <typeparamref name="TContext"/>'s database, and starts a background service that deletes expired
    /// claims. <typeparamref name="TContext"/> must be registered (<c>AddDbContext</c> or <c>AddDbContextPool</c>) and
    /// its model must call <c>AddWebhookDeliveries()</c>. Call it before or after <c>AddWebhookSignatures</c>.
    /// </summary>
    /// <typeparam name="TContext">The context that holds the claims.</typeparam>
    /// <param name="services">The services.</param>
    /// <param name="configure">Sets how often expired claims are deleted, or turns that off; optional.</param>
    /// <returns>The services.</returns>
    public static IServiceCollection AddWebhookEntityFrameworkReplayGuard<TContext>(
        this IServiceCollection services,
        Action<EntityFrameworkWebhookReplayGuardOptions>? configure = null)
        where TContext : DbContext
    {
        ArgumentNullException.ThrowIfNull(services);
        var options = services.AddOptions<EntityFrameworkWebhookReplayGuardOptions>()
            .Validate(settings => settings.PurgeEvery is null || settings.PurgeEvery > TimeSpan.Zero, "PurgeEvery must be positive, or null to turn the purge off.")
            .ValidateOnStart();
        if (configure is not null)
        {
            options.Configure(configure);
        }

        services.TryAddSingleton(TimeProvider.System);
        services.TryAddSingleton<EntityFrameworkWebhookReplayGuard<TContext>>();
        services.Replace(ServiceDescriptor.Singleton<IWebhookReplayGuard>(provider =>
            provider.GetRequiredService<EntityFrameworkWebhookReplayGuard<TContext>>()));
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IHostedService, WebhookDeliveryPurgeService<TContext>>());
        return services;
    }
}
