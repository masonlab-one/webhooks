using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;
using StackExchange.Redis;

namespace MasonLab.Webhooks.Signatures.Redis.Tests;

/// <summary>
/// One Redis container for the tests. The image is redis:8 unless REDIS_IMAGE names another (CI also runs the oldest
/// supported, redis:7.4). Without Docker the tests skip locally and fail when CI=true.
/// </summary>
public sealed class RedisFixture : IAsyncLifetime
{
    private IContainer? _container;

    public static string Image => Environment.GetEnvironmentVariable("REDIS_IMAGE") is { Length: > 0 } image ? image : "redis:8";

    public string? Unavailable { get; private set; }

    public string ConnectionString { get; private set; } = string.Empty;

    private static bool IsCi => string.Equals(Environment.GetEnvironmentVariable("CI"), "true", StringComparison.OrdinalIgnoreCase);

    public async ValueTask InitializeAsync()
    {
        try
        {
            _container = new ContainerBuilder(Image)
                .WithPortBinding(6379, true)
                .WithWaitStrategy(Wait.ForUnixContainer().UntilCommandIsCompleted("redis-cli", "ping"))
                .Build();
            await _container.StartAsync();
            ConnectionString = $"{_container.Hostname}:{_container.GetMappedPublicPort(6379)}";
        }
        catch (DockerUnavailableException exception) when (!IsCi)
        {
            Unavailable = $"Docker is not available ({exception.Message})";
        }
    }

    public void Require()
    {
        if (Unavailable is not null)
        {
            Assert.Skip(Unavailable + "; set CI=true to make this a failure.");
        }
    }

    public async Task<ConnectionMultiplexer> ConnectAsync()
    {
        Require();
        return await ConnectionMultiplexer.ConnectAsync(ConnectionString);
    }

    public async ValueTask DisposeAsync()
    {
        if (_container is not null)
        {
            await _container.DisposeAsync();
        }
    }
}
