using System.Collections.Concurrent;
using MasonLab.Webhooks.Signatures.AspNetCore;
using Microsoft.Extensions.Options;
using StackExchange.Redis;

namespace MasonLab.Webhooks.Signatures.Redis;

/// <summary>
/// Claims delivery ids in Redis with one atomic <c>SET key token NX PX</c>, so when several instances receive the same
/// delivery at once, exactly one of them runs the handler. A release deletes the key only while it still holds this
/// claim's token, so a late release never removes a claim another instance made after this one expired.
/// </summary>
public sealed class RedisWebhookReplayGuard : IWebhookReplayGuard
{
    // Deletes the key only when it still holds the token of the claim being released.
    private const string ReleaseScript = """
        if redis.call('get', KEYS[1]) == ARGV[1] then
            return redis.call('del', KEYS[1])
        end
        return 0
        """;

    private readonly IConnectionMultiplexer _redis;
    private readonly RedisWebhookReplayGuardOptions _options;
    private static readonly TimeSpan SweepEvery = TimeSpan.FromMinutes(1);

    private readonly ConcurrentDictionary<string, Claim> _claims = new(StringComparer.Ordinal);
    private readonly TimeProvider _time;
    private long _nextSweep;

    /// <summary>Creates the guard.</summary>
    /// <param name="redis">The shared connection.</param>
    /// <param name="options">The key prefix and database.</param>
    /// <param name="time">The clock, used to forget claims that have expired in Redis.</param>
    public RedisWebhookReplayGuard(IConnectionMultiplexer redis, IOptions<RedisWebhookReplayGuardOptions> options, TimeProvider time)
    {
        ArgumentNullException.ThrowIfNull(redis);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(time);
        _redis = redis;
        _options = options.Value;
        _time = time;
    }

    /// <inheritdoc/>
    public async ValueTask<bool> TryClaimAsync(string name, string deliveryId, TimeSpan keepFor, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrEmpty(name);
        ArgumentException.ThrowIfNullOrEmpty(deliveryId);
        if (keepFor <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(keepFor), keepFor, "A claim must last a positive time.");
        }

        SweepExpired();
        var key = Key(name, deliveryId);
        var token = Guid.NewGuid().ToString("N");
        var claimed = await Database().StringSetAsync(key, token, keepFor, When.NotExists).WaitAsync(cancellationToken).ConfigureAwait(false);
        if (claimed)
        {
            _claims[key] = new Claim(token, _time.GetUtcNow() + keepFor);
        }

        return claimed;
    }

    /// <inheritdoc/>
    public async ValueTask ReleaseAsync(string name, string deliveryId, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrEmpty(name);
        ArgumentException.ThrowIfNullOrEmpty(deliveryId);
        var key = Key(name, deliveryId);
        if (_claims.TryRemove(key, out var claim))
        {
            await Database().ScriptEvaluateAsync(ReleaseScript, [key], [claim.Token]).WaitAsync(cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>How many claims this instance still remembers a token for; for tests.</summary>
    internal int TrackedClaims => _claims.Count;

    // Deliveries that succeed are never released, so forget their tokens once Redis has expired the key anyway.
    private void SweepExpired()
    {
        var now = _time.GetUtcNow();
        var next = Interlocked.Read(ref _nextSweep);
        if (now.UtcTicks < next || Interlocked.CompareExchange(ref _nextSweep, (now + SweepEvery).UtcTicks, next) != next)
        {
            return;
        }

        foreach (var (key, claim) in _claims)
        {
            if (claim.ExpiresAt <= now)
            {
                _claims.TryRemove(KeyValuePair.Create(key, claim));
            }
        }
    }

    private IDatabase Database() => _redis.GetDatabase(_options.Database);

    private readonly record struct Claim(string Token, DateTimeOffset ExpiresAt);

    private string Key(string name, string deliveryId) => $"{_options.KeyPrefix}{name}:{deliveryId}";
}
