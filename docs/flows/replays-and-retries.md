# Replays and retries

_Step 5 of 8 in the [reading order](../README.md#reading-order)._

A signature proves who sent a delivery, not that it is new. Someone who captured a delivery could send it again. Two
checks stop that.

## The timestamp window

Schemes that sign a timestamp refuse deliveries signed more than `Tolerance` away from now, in either direction
(default 5 minutes). The time comes from the `TimeProvider` in the container, so tests can fix it.

```csharp
builder.Services.AddWebhookSignatures(options =>
{
    options.Tolerance = TimeSpan.FromMinutes(5);
    // ...
});
```

## The replay guard

Each verified delivery id is claimed once, for twice the tolerance. A second delivery with the same id is refused.

```mermaid
sequenceDiagram
    participant P as Provider
    participant M as Middleware
    participant G as Replay guard
    participant H as Your handler
    P->>M: delivery msg_1
    M->>G: claim msg_1
    G-->>M: claimed
    M->>H: run
    H-->>M: 503 (database down)
    M->>G: release msg_1
    M-->>P: 503
    P->>M: retry msg_1
    M->>G: claim msg_1
    G-->>M: claimed
    M->>H: run
    H-->>M: 200
    M-->>P: 200
    P->>M: same delivery again
    M->>G: claim msg_1
    G-->>M: already claimed
    M-->>P: 401
```

When your handler throws or answers 5xx, the claim is released, so the provider's retry gets through. Answer 2xx only
once the event is safely stored.

The default guard uses `IDistributedCache`, and `AddWebhookSignatures` adds the in-memory cache, which is right for one
instance. Its claim is a read followed by a write, so with a shared cache two copies arriving at the same moment on two
instances could both pass.

### Several instances: the Redis guard

`MasonLab.Webhooks.Signatures.Redis` claims each id with one atomic `SET key token NX PX`, so exactly one instance wins:

```sh
dotnet add package MasonLab.Webhooks.Signatures.Redis
```

```csharp
builder.Services.AddSingleton<IConnectionMultiplexer>(
    ConnectionMultiplexer.Connect(builder.Configuration.GetConnectionString("redis")!));
builder.Services.AddWebhookSignatures(options => options.Add("stripe", WebhookSchemes.Stripe, secret));
builder.Services.AddWebhookRedisReplayGuard(options => options.KeyPrefix = "billing-webhooks:");
```

It uses the `IConnectionMultiplexer` in the container, such as the one Aspire's Redis integration registers; pass
`connection:` to pick another. Keys are `{KeyPrefix}{name}:{deliveryId}` (default prefix `masonlab-webhooks:`), in
the connection's default database unless `Database` is set. A release deletes the key only while it still holds this
claim's token, so a slow request that releases after its claim expired never removes a claim another instance made
since. Tested on Redis 7.4 and 8.

### Your own store

For another store, implement `IWebhookReplayGuard` with an atomic insert, such as a unique key in your database:

```csharp
builder.Services.AddSingleton<IWebhookReplayGuard, DatabaseReplayGuard>();
```

Register it before or after `AddWebhookSignatures`; the built-in one is only added when none is registered.

## Still store events idempotently

The guard keeps ids only for twice the window. Providers may retry for days, and a retry after the claim expired gets
through. Store each event under `DeliveryId` (or the provider's event id) with a unique key, and treat a duplicate as
done.

To turn the guard off, set `RejectReplays = false`.

---

Previous: [Keys: rotation and tenants](keys.md) · Next: [Send webhooks](send-webhooks.md)
