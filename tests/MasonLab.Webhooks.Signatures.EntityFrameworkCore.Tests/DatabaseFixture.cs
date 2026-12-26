using DotNet.Testcontainers.Builders;
using Microsoft.EntityFrameworkCore;

namespace MasonLab.Webhooks.Signatures.EntityFrameworkCore.Tests;

/// <summary>
/// One database for a test class, with the claims table created. Server databases run in Docker: without it the tests
/// skip locally and fail when CI=true. Each engine's image can be changed with an environment variable, so CI also runs
/// the oldest supported release.
/// </summary>
public abstract class DatabaseFixture : IAsyncLifetime
{
    public string? Unavailable { get; private set; }

    private static bool IsCi => string.Equals(Environment.GetEnvironmentVariable("CI"), "true", StringComparison.OrdinalIgnoreCase);

    /// <summary>Points the options at this database.</summary>
    public abstract void Configure(DbContextOptionsBuilder options);

    public async ValueTask InitializeAsync()
    {
        try
        {
            await StartAsync();
        }
        catch (DockerUnavailableException exception) when (!IsCi)
        {
            Unavailable = $"Docker is not available ({exception.Message})";
            return;
        }

        await using var context = CreateContext();
        await context.Database.EnsureCreatedAsync();
    }

    public void Require()
    {
        if (Unavailable is not null)
        {
            Assert.Skip(Unavailable + "; set CI=true to make this a failure.");
        }
    }

    public TestDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<TestDbContext>();
        Configure(options);
        return new TestDbContext(options.Options);
    }

    public async ValueTask DisposeAsync()
    {
        await StopAsync();
        GC.SuppressFinalize(this);
    }

    protected abstract Task StartAsync();

    protected abstract ValueTask StopAsync();

    protected static string Image(string variable, string fallback) =>
        Environment.GetEnvironmentVariable(variable) is { Length: > 0 } image ? image : fallback;
}
