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

### Several instances: the EF Core guard

`MasonLab.Webhooks.Signatures.EntityFrameworkCore` claims each id with a row in your own database. The row's key is the
registration name and the delivery id, so when two instances insert the same delivery at once, the database accepts
exactly one:

```sh
dotnet add package MasonLab.Webhooks.Signatures.EntityFrameworkCore
```

```csharp
public sealed class BillingDbContext(DbContextOptions<BillingDbContext> options) : DbContext(options)
{
    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.AddWebhookDeliveries(); // table WebhookDeliveries; pass a name and schema to change it
}

builder.Services.AddDbContext<BillingDbContext>(options => options.UseNpgsql(connectionString));
builder.Services.AddWebhookSignatures(options => options.Add("stripe", WebhookSchemes.Stripe, secret));
builder.Services.AddWebhookEntityFrameworkReplayGuard<BillingDbContext>();
```

Then add a migration for the new table. Each claim runs in its own context, outside your handler's work, so the claim
is in place before the handler starts.

```mermaid
flowchart TD
    A[Delivery verified] --> B{Live claim for<br/>name + delivery id?}
    B -- yes --> R[401 Replayed]
    B -- no --> C[Delete an expired claim<br/>for that id, if any]
    C --> D[Insert the claim row]
    D -- inserted --> H[Run the handler]
    D -- unique key violation --> R
```

- **Expired claims:** a claim whose time has passed is deleted just before a new one is inserted. A background
  service also deletes all expired rows every hour; set `PurgeEvery` to change that, or to `null` and call
  `PurgeExpiredAsync()` from your own job runner.
- **Releases:** a release deletes the row only while it still holds this claim's token, as with Redis.
- **Long ids:** ids longer than 200 characters are stored as `sha256:` and their hash. Registration names can be at
  most 100 characters.
- **Providers:** any relational EF Core provider. Tested on PostgreSQL 17 and 19, SQL Server 2022 and 2025, MySQL 8.4
  and 9.7, and SQLite. A naming convention you apply (such as snake case) also applies to this table.

### Your own store

For another store, implement `IWebhookReplayGuard` with an atomic insert:

```csharp
builder.Services.AddSingleton<IWebhookReplayGuard, MyReplayGuard>();
```

Register it before or after `AddWebhookSignatures`; the built-in one is only added when none is registered.

## Still store events idempotently

The guard keeps ids only for twice the window. Providers may retry for days, and a retry after the claim expired gets
through. Store each event under `DeliveryId` (or the provider's event id) with a unique key, and treat a duplicate as
done.

To turn the guard off, set `RejectReplays = false`.

---

Previous: [Keys: rotation and tenants](keys.md) · Next: [Send webhooks](send-webhooks.md)
