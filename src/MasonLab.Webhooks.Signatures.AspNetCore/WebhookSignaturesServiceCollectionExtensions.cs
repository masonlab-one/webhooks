using MasonLab.Webhooks.Signatures.AspNetCore;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Microsoft.Extensions.DependencyInjection;

/// <summary>Registers webhook signature verification.</summary>
public static class WebhookSignaturesServiceCollectionExtensions
{
    /// <summary>
    /// Adds the named receivers, the default key source, the default replay guard on <c>IDistributedCache</c> (an
    /// in-memory cache unless you registered one) and <see cref="TimeProvider.System"/> unless one is registered.
    /// </summary>
    /// <param name="services">The services.</param>
    /// <param name="configure">Adds receivers and sets the limits.</param>
    /// <returns>The services, for chaining.</returns>
    public static IServiceCollection AddWebhookSignatures(this IServiceCollection services, Action<WebhookSignaturesOptions> configure)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configure);
        services.AddOptions<WebhookSignaturesOptions>()
            .Configure(configure)
            .Validate(options => options.Tolerance > TimeSpan.Zero, "Tolerance must be positive.")
            .Validate(options => options.MaxBodyBytes > 0, "MaxBodyBytes must be positive.")
            .ValidateOnStart();
        services.AddDistributedMemoryCache();
        services.TryAddSingleton(TimeProvider.System);
        services.TryAddSingleton<IWebhookKeySource, OptionsWebhookKeySource>();
        services.TryAddSingleton<IWebhookReplayGuard, DistributedCacheWebhookReplayGuard>();
        return services;
    }
}
