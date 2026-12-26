using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace MasonLab.Webhooks.Signatures.EntityFrameworkCore.Tests;

/// <summary>The guard's rules, run against every database engine by the classes below.</summary>
public abstract class ReplayGuardTests<TFixture>(TFixture database) : IClassFixture<TFixture>
    where TFixture : DatabaseFixture
{
    private static readonly TimeSpan Keep = TimeSpan.FromMinutes(10);
    private static readonly DateTimeOffset Start = new(2026, 12, 26, 9, 0, 0, TimeSpan.Zero);

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    private static string Id() => "msg_" + Guid.NewGuid().ToString("N");

    // Each call stands for one app instance: its own container, its own contexts, the same database.
    private ServiceProvider Instance(TimeProvider? time = null)
    {
        database.Require();
        var services = new ServiceCollection();
        services.AddDbContext<TestDbContext>(database.Configure);
        services.AddSingleton(time ?? TimeProvider.System);
        services.AddSingleton<EntityFrameworkWebhookReplayGuard<TestDbContext>>();
        return services.BuildServiceProvider();
    }

    private static EntityFrameworkWebhookReplayGuard<TestDbContext> Guard(IServiceProvider instance) =>
        instance.GetRequiredService<EntityFrameworkWebhookReplayGuard<TestDbContext>>();

    [Fact]
    public async Task Claims_a_delivery_once()
    {
        await using var instance = Instance();
        var guard = Guard(instance);
        var id = Id();

        Assert.True(await guard.TryClaimAsync("polar", id, Keep, Cancel));
        Assert.False(await guard.TryClaimAsync("polar", id, Keep, Cancel));
        Assert.True(await guard.TryClaimAsync("stripe", id, Keep, Cancel));
    }

    [Fact]
    public async Task Exactly_one_of_many_racing_instances_wins()
    {
        await using var first = Instance();
        await using var second = Instance();
        EntityFrameworkWebhookReplayGuard<TestDbContext>[] guards = [Guard(first), Guard(second)];
        var id = Id();
        using var start = new ManualResetEventSlim();

        var claims = Enumerable.Range(0, 20).Select(i => Task.Run(async () =>
        {
            start.Wait(Cancel);
            return await guards[i % 2].TryClaimAsync("polar", id, Keep, Cancel);
        }, Cancel)).ToList();
        start.Set();
        var results = await Task.WhenAll(claims);

        Assert.Equal(1, results.Count(claimed => claimed));
    }

    [Fact]
    public async Task A_released_delivery_can_be_claimed_again()
    {
        await using var instance = Instance();
        var guard = Guard(instance);
        var id = Id();

        await guard.TryClaimAsync("polar", id, Keep, Cancel);
        await guard.ReleaseAsync("polar", id, Cancel);

        Assert.True(await guard.TryClaimAsync("polar", id, Keep, Cancel));
        Assert.Equal(1, guard.TrackedClaims);
    }

    [Fact]
    public async Task An_expired_claim_can_be_claimed_again()
    {
        var time = new ManualTimeProvider(Start);
        await using var instance = Instance(time);
        var guard = Guard(instance);
        var id = Id();

        await guard.TryClaimAsync("polar", id, Keep, Cancel);
        time.Now += Keep;

        Assert.True(await guard.TryClaimAsync("polar", id, Keep, Cancel));
    }

    [Fact]
    public async Task A_late_release_never_removes_another_instances_claim()
    {
        var time = new ManualTimeProvider(Start);
        await using var slowInstance = Instance(time);
        await using var otherInstance = Instance(time);
        var slow = Guard(slowInstance);
        var other = Guard(otherInstance);
        var id = Id();

        Assert.True(await slow.TryClaimAsync("polar", id, Keep, Cancel));
        time.Now += Keep + TimeSpan.FromSeconds(1);
        Assert.True(await other.TryClaimAsync("polar", id, Keep, Cancel));
        await slow.ReleaseAsync("polar", id, Cancel);

        Assert.False(await other.TryClaimAsync("polar", id, Keep, Cancel));
    }

    [Fact]
    public async Task Releasing_what_this_instance_never_claimed_does_nothing()
    {
        await using var first = Instance();
        await using var second = Instance();
        var id = Id();

        await Guard(first).TryClaimAsync("polar", id, Keep, Cancel);
        await Guard(second).ReleaseAsync("polar", id, Cancel);

        Assert.False(await Guard(second).TryClaimAsync("polar", id, Keep, Cancel));
    }

    [Fact]
    public async Task Stores_a_long_delivery_id_as_its_hash()
    {
        await using var instance = Instance();
        var guard = Guard(instance);
        var id = new string('x', 150) + Guid.NewGuid().ToString("N") + new string('y', 150);

        Assert.True(await guard.TryClaimAsync("polar", id, Keep, Cancel));
        Assert.False(await guard.TryClaimAsync("polar", id, Keep, Cancel));

        await using var context = database.CreateContext();
        var stored = EntityFrameworkWebhookReplayGuard<TestDbContext>.StoredId(id);
        Assert.StartsWith("sha256:", stored, StringComparison.Ordinal);
        Assert.True(await context.Set<WebhookDelivery>().AnyAsync(row => row.DeliveryId == stored, Cancel));
    }

    [Fact]
    public async Task Purge_deletes_only_expired_claims()
    {
        // A name of its own keeps other tests' rows out of the count.
        var name = "purge-" + Guid.NewGuid().ToString("N")[..8];
        var time = new ManualTimeProvider(DateTimeOffset.UtcNow.AddYears(-1));
        await using var instance = Instance(time);
        var guard = Guard(instance);
        await guard.TryClaimAsync(name, Id(), TimeSpan.FromMinutes(1), Cancel);
        await guard.TryClaimAsync(name, Id(), TimeSpan.FromMinutes(1), Cancel);
        await guard.TryClaimAsync(name, Id(), TimeSpan.FromDays(800), Cancel);
        time.Now += TimeSpan.FromMinutes(2);

        Assert.True(await guard.PurgeExpiredAsync(Cancel) >= 2);

        await using var context = database.CreateContext();
        Assert.Equal(1, await context.Set<WebhookDelivery>().CountAsync(row => row.Name == name, Cancel));
    }

    [Fact]
    public async Task Refuses_a_name_longer_than_the_column()
    {
        await using var instance = Instance();

        await Assert.ThrowsAsync<ArgumentException>(() =>
            Guard(instance).TryClaimAsync(new string('n', WebhookDelivery.MaxNameLength + 1), Id(), Keep, Cancel).AsTask());
    }
}

public sealed class SqliteReplayGuardTests(SqliteFixture database) : ReplayGuardTests<SqliteFixture>(database);

public sealed class PostgreSqlReplayGuardTests(PostgreSqlFixture database) : ReplayGuardTests<PostgreSqlFixture>(database);

public sealed class SqlServerReplayGuardTests(SqlServerFixture database) : ReplayGuardTests<SqlServerFixture>(database);

#if !NET11_0_OR_GREATER
public sealed class MySqlReplayGuardTests(MySqlFixture database) : ReplayGuardTests<MySqlFixture>(database);
#endif
