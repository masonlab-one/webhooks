using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using MasonLab.Webhooks.Signatures.AspNetCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace MasonLab.Webhooks.Signatures.EntityFrameworkCore;

/// <summary>
/// Claims delivery ids with a row in your own database. The row's key is the registration name and the delivery id,
/// so when several instances receive the same delivery at once, the database lets exactly one insert succeed and only
/// that instance runs the handler. A claim that has expired is deleted before a new one is inserted, and a release
/// deletes the row only while it still holds this claim's token. Any relational EF Core provider works.
/// </summary>
/// <typeparam name="TContext">The context whose model calls <c>AddWebhookDeliveries()</c>.</typeparam>
public sealed class EntityFrameworkWebhookReplayGuard<TContext> : IWebhookReplayGuard
    where TContext : DbContext
{
    private const string HashPrefix = "sha256:";
    private const long SweepEveryTicks = TimeSpan.TicksPerMinute;

    private readonly IServiceScopeFactory _scopes;
    private readonly TimeProvider _time;
    private readonly ConcurrentDictionary<(string Name, string DeliveryId), Claim> _claims = new();
    private long _nextSweep;

    /// <summary>Creates the guard.</summary>
    /// <param name="scopes">Creates a scope, and a context, for each call.</param>
    /// <param name="time">The clock.</param>
    public EntityFrameworkWebhookReplayGuard(IServiceScopeFactory scopes, TimeProvider time)
    {
        ArgumentNullException.ThrowIfNull(scopes);
        ArgumentNullException.ThrowIfNull(time);
        _scopes = scopes;
        _time = time;
    }

    /// <inheritdoc/>
    public async ValueTask<bool> TryClaimAsync(string name, string deliveryId, TimeSpan keepFor, CancellationToken cancellationToken)
    {
        var key = Key(name, deliveryId);
        if (keepFor <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(keepFor), keepFor, "A claim must last a positive time.");
        }

        SweepExpired();
        var now = _time.GetUtcNow().UtcDateTime;
        var claim = new Claim(Guid.NewGuid().ToString("N"), now + keepFor);
        await using var scope = _scopes.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<TContext>();
        var deliveries = context.Set<WebhookDelivery>();

        // A replay usually arrives well after the first delivery: answer it from the table, so the insert below only
        // fails on a real race and EF Core logs no error for an ordinary replay.
        if (await deliveries.AnyAsync(
                delivery => delivery.Name == key.Name && delivery.DeliveryId == key.DeliveryId && delivery.ExpiresAt > now,
                cancellationToken).ConfigureAwait(false))
        {
            return false;
        }

        // An expired claim no longer guards anything: remove it so the insert below can take its place.
        await deliveries
            .Where(delivery => delivery.Name == key.Name && delivery.DeliveryId == key.DeliveryId && delivery.ExpiresAt <= now)
            .ExecuteDeleteAsync(cancellationToken)
            .ConfigureAwait(false);

        var row = new WebhookDelivery { Name = key.Name, DeliveryId = key.DeliveryId, Token = claim.Token, ExpiresAt = claim.ExpiresAt };
        deliveries.Add(row);
        try
        {
            await context.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (DbUpdateException)
        {
            // Providers word a unique-key violation differently, so ask the table instead of reading the error.
            context.ChangeTracker.Clear();
            if (await deliveries.AnyAsync(delivery => delivery.Name == key.Name && delivery.DeliveryId == key.DeliveryId, cancellationToken)
                .ConfigureAwait(false))
            {
                return false;
            }

            throw;
        }

        _claims[key] = claim;
        return true;
    }

    /// <inheritdoc/>
    public async ValueTask ReleaseAsync(string name, string deliveryId, CancellationToken cancellationToken)
    {
        var key = Key(name, deliveryId);
        if (!_claims.TryRemove(key, out var claim))
        {
            return;
        }

        await using var scope = _scopes.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<TContext>();
        await context.Set<WebhookDelivery>()
            .Where(delivery => delivery.Name == key.Name && delivery.DeliveryId == key.DeliveryId && delivery.Token == claim.Token)
            .ExecuteDeleteAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Deletes every claim that has expired. The background service calls it on <c>PurgeEvery</c>; call it yourself
    /// from a job runner when you turn that service off.
    /// </summary>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>How many rows were deleted.</returns>
    public async Task<int> PurgeExpiredAsync(CancellationToken cancellationToken = default)
    {
        var now = _time.GetUtcNow().UtcDateTime;
        await using var scope = _scopes.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<TContext>();
        return await context.Set<WebhookDelivery>()
            .Where(delivery => delivery.ExpiresAt <= now)
            .ExecuteDeleteAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>How many claims this instance still remembers a token for; for tests.</summary>
    internal int TrackedClaims => _claims.Count;

    /// <summary>The key a delivery id is stored under: the id itself, or <c>sha256:</c> and its hash when it is too long.</summary>
    internal static string StoredId(string deliveryId) =>
        deliveryId.Length <= WebhookDelivery.MaxDeliveryIdLength
            ? deliveryId
            : HashPrefix + Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(deliveryId)));

    private static (string Name, string DeliveryId) Key(string name, string deliveryId)
    {
        ArgumentException.ThrowIfNullOrEmpty(name);
        ArgumentException.ThrowIfNullOrEmpty(deliveryId);
        if (name.Length > WebhookDelivery.MaxNameLength)
        {
            throw new ArgumentException($"A registration name can be at most {WebhookDelivery.MaxNameLength} characters.", nameof(name));
        }

        return (name, StoredId(deliveryId));
    }

    // Deliveries that succeed are never released, so forget their tokens once the claim has expired anyway.
    private void SweepExpired()
    {
        var now = _time.GetUtcNow();
        var next = Interlocked.Read(ref _nextSweep);
        if (now.UtcTicks < next || Interlocked.CompareExchange(ref _nextSweep, now.UtcTicks + SweepEveryTicks, next) != next)
        {
            return;
        }

        foreach (var (key, claim) in _claims)
        {
            if (claim.ExpiresAt <= now.UtcDateTime)
            {
                _claims.TryRemove(KeyValuePair.Create(key, claim));
            }
        }
    }

    private readonly record struct Claim(string Token, DateTime ExpiresAt);
}
