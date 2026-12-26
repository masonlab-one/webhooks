# Troubleshooting and FAQ

_Step 8 of 8 in the [reading order](README.md#reading-order)._

## Every delivery is refused with `SignatureMismatch`

- **Wrong secret format.** Use the scheme's `KeyFromSecret`. A Stripe secret is used as written; a Standard Webhooks
  secret is decoded from base64.
- **Test and live secrets mixed up**, or the secret of another endpoint in the same dashboard.
- **The body changed on the way.** A proxy or a middleware before `UseWebhookSignatures()` that rewrites or
  decompresses the body breaks the signature. Put the webhook middleware early, right after `UseRouting()`.

## `TimestampOutsideWindow`

The server clock is off, or the delivery is old. Check NTP on the host. Raising `Tolerance` widens the replay window
too, so prefer fixing the clock.

## `InvalidOperationException`: "no verified delivery reached it"

The endpoint is guarded but `UseWebhookSignatures()` is missing, or it runs before `UseRouting()`. Add it after
routing.

## `InvalidOperationException`: "No webhook signature registration named"

The name in the attribute doesn't match a name given to `Add` or `AddWithKeySource`. Names are case-sensitive.

## A retry of a failed delivery is refused as `Replayed`

The handler answered 2xx or 4xx, so the claim was kept. Answer 5xx (or let the exception through) when the event
could not be stored, so the claim is released.

## Does it work behind a load balancer?

Yes. Add `MasonLab.Webhooks.Signatures.Redis` and call `AddWebhookRedisReplayGuard()`, or add
`MasonLab.Webhooks.Signatures.EntityFrameworkCore` and call `AddWebhookEntityFrameworkReplayGuard<TContext>()`, so all
instances share atomic claims. You can also register your own `IWebhookReplayGuard`.

## The EF Core guard fails with "relation WebhookDeliveries does not exist"

The model maps the table but the database doesn't have it yet. Call `modelBuilder.AddWebhookDeliveries()` in
`OnModelCreating`, then add and apply a migration.

## Mailgun webhooks are refused as `MissingSignature`

The scheme reads JSON bodies and `application/x-www-form-urlencoded` posts. Legacy webhooks sent as
`multipart/form-data` are not read; switch the webhook to Mailgun's current JSON format.

## Can I use it outside ASP.NET Core?

Yes: the core package has no dependencies. Build a `WebhookRequest` from your headers and raw body, and call
`Verify`.

## Why not verify inside the handler?

By then the body has been parsed, possibly by a different serializer setting, and the raw bytes may be gone. Checking
in the middleware means a forged request never reaches your JSON parser.

---

Previous: [API reference](reference.md)
