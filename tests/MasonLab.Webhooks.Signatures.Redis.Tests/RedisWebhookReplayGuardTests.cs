using Microsoft.Extensions.Options;
using StackExchange.Redis;

namespace MasonLab.Webhooks.Signatures.Redis.Tests;

public sealed class RedisWebhookReplayGuardTests(RedisFixture redis) : IClassFixture<RedisFixture>
{
    private static readonly TimeSpan Keep = TimeSpan.FromMinutes(10);

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    private static RedisWebhookReplayGuard Guard(IConnectionMultiplexer connection, TimeProvider? time = null, string prefix = "test:") =>
        new(connection, Options.Create(new RedisWebhookReplayGuardOptions { KeyPrefix = prefix }), time ?? TimeProvider.System);

    private static string Id() => "msg_" + Guid.NewGuid().ToString("N");

    [Fact]
    public async Task Claims_a_delivery_once()
    {
        await using var connection = await redis.ConnectAsync();
        var guard = Guard(connection);
        var id = Id();

        Assert.True(await guard.TryClaimAsync("polar", id, Keep, Cancel));
        Assert.False(await guard.TryClaimAsync("polar", id, Keep, Cancel));
        Assert.True(await guard.TryClaimAsync("stripe", id, Keep, Cancel));
    }

    [Fact]
    public async Task Exactly_one_of_many_racing_instances_wins()
    {
        // Two connections stand for two app instances; each fires 50 claims for the same delivery at once.
        await using var first = await redis.ConnectAsync();
        await using var second = await redis.ConnectAsync();
        RedisWebhookReplayGuard[] guards = [Guard(first), Guard(second)];
        var id = Id();
        using var start = new ManualResetEventSlim();

        var claims = Enumerable.Range(0, 100).Select(i => Task.Run(async () =>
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
        await using var connection = await redis.ConnectAsync();
        var guard = Guard(connection);
        var id = Id();

        await guard.TryClaimAsync("polar", id, Keep, Cancel);
        await guard.ReleaseAsync("polar", id, Cancel);

        Assert.True(await guard.TryClaimAsync("polar", id, Keep, Cancel));
    }

    [Fact]
    public async Task A_late_release_never_removes_another_instances_claim()
    {
        await using var connection = await redis.ConnectAsync();
        var slow = Guard(connection);
        var other = Guard(connection);
        var id = Id();

        Assert.True(await slow.TryClaimAsync("polar", id, TimeSpan.FromMilliseconds(300), Cancel));
        await Task.Delay(600, Cancel);
        Assert.True(await other.TryClaimAsync("polar", id, Keep, Cancel));
        await slow.ReleaseAsync("polar", id, Cancel);

        Assert.False(await other.TryClaimAsync("polar", id, Keep, Cancel));
    }

    [Fact]
    public async Task Releasing_what_this_instance_never_claimed_does_nothing()
    {
        await using var connection = await redis.ConnectAsync();
        var owner = Guard(connection);
        var stranger = Guard(connection);
        var id = Id();

        await owner.TryClaimAsync("polar", id, Keep, Cancel);
        await stranger.ReleaseAsync("polar", id, Cancel);

        Assert.False(await owner.TryClaimAsync("polar", id, Keep, Cancel));
    }

    [Fact]
    public async Task The_claim_expires_in_Redis()
    {
        await using var connection = await redis.ConnectAsync();
        var guard = Guard(connection);
        var id = Id();

        await guard.TryClaimAsync("polar", id, TimeSpan.FromSeconds(30), Cancel);
        var ttl = await connection.GetDatabase().KeyTimeToLiveAsync($"test:polar:{id}");

        Assert.InRange(ttl!.Value, TimeSpan.FromSeconds(25), TimeSpan.FromSeconds(30));
    }

    [Fact]
    public async Task Uses_the_key_prefix_and_database()
    {
        await using var connection = await redis.ConnectAsync();
        var guard = new RedisWebhookReplayGuard(connection,
            Options.Create(new RedisWebhookReplayGuardOptions { KeyPrefix = "app-a:", Database = 3 }), TimeProvider.System);
        var id = Id();

        await guard.TryClaimAsync("polar", id, Keep, Cancel);

        Assert.True(await connection.GetDatabase(3).KeyExistsAsync($"app-a:polar:{id}"));
        Assert.False(await connection.GetDatabase().KeyExistsAsync($"app-a:polar:{id}"));
    }

    [Fact]
    public async Task Forgets_tokens_of_claims_that_expired()
    {
        await using var connection = await redis.ConnectAsync();
        var time = new ManualTimeProvider(DateTimeOffset.UtcNow);
        var guard = Guard(connection, time);

        await guard.TryClaimAsync("polar", Id(), TimeSpan.FromMinutes(1), Cancel);
        await guard.TryClaimAsync("polar", Id(), TimeSpan.FromMinutes(1), Cancel);
        Assert.Equal(2, guard.TrackedClaims);

        time.Now += TimeSpan.FromMinutes(2);
        await guard.TryClaimAsync("polar", Id(), TimeSpan.FromMinutes(1), Cancel);

        Assert.Equal(1, guard.TrackedClaims);
    }

    [Fact]
    public async Task Refuses_a_claim_without_a_lifetime()
    {
        await using var connection = await redis.ConnectAsync();

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => Guard(connection).TryClaimAsync("polar", Id(), TimeSpan.Zero, Cancel).AsTask());
    }
}
