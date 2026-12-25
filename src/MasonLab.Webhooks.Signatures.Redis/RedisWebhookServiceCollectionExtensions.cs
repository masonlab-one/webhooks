using MasonLab.Webhooks.Signatures.AspNetCore;
using MasonLab.Webhooks.Signatures.Redis;
using Microsoft.Extensions.DependencyInjection.Extensions;
using StackExchange.Redis;

namespace Microsoft.Extensions.DependencyInjection;

/// <summary>Registers the Redis replay guard.</summary>
public static class RedisWebhookServiceCollectionExtensions
{
    /// <summary>
    /// Replaces the default replay guard with <see cref="RedisWebhookReplayGuard"/>. Uses the
    /// <see cref="IConnectionMultiplexer"/> registered in the container unless <paramref name="connection"/> gives one.
    /// Call it before or after <c>AddWebhookSignatures</c>.
    /// </summary>
    /// <param name="services">The services.</param>
    /// <param name="configure">Sets the key prefix or database; optional.</param>
    /// <param name="connection">Picks the connection, when it is not the registered <see cref="IConnectionMultiplexer"/>.</param>
    /// <returns>The services.</returns>
    public static IServiceCollection AddWebhookRedisReplayGuard(
        this IServiceCollection services,
        Action<RedisWebhookReplayGuardOptions>? configure = null,
        Func<IServiceProvider, IConnectionMultiplexer>? connection = null)
    {
        ArgumentNullException.ThrowIfNull(services);
        var options = services.AddOptions<RedisWebhookReplayGuardOptions>()
            .Validate(settings => !string.IsNullOrEmpty(settings.KeyPrefix), "KeyPrefix must not be empty.")
            .ValidateOnStart();
        if (configure is not null)
        {
            options.Configure(configure);
        }

        services.TryAddSingleton(TimeProvider.System);
        services.Replace(ServiceDescriptor.Singleton<IWebhookReplayGuard>(provider => new RedisWebhookReplayGuard(
            connection?.Invoke(provider) ?? provider.GetRequiredService<IConnectionMultiplexer>(),
            provider.GetRequiredService<Microsoft.Extensions.Options.IOptions<RedisWebhookReplayGuardOptions>>(),
            provider.GetRequiredService<TimeProvider>())));
        return services;
    }
}
