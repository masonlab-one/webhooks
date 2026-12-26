# API reference

_Step 7 of 8 in the [reading order](README.md#reading-order)._

## MasonLab.Webhooks.Signatures

### `IWebhookSignatureScheme`

| Member | What it does |
| --- | --- |
| `WebhookKey KeyFromSecret(string secret)` | The key a secret stands for, as this provider writes secrets. |
| `WebhookVerification Verify(WebhookRequest request, IReadOnlyList<WebhookKey> keys, DateTimeOffset now, TimeSpan tolerance)` | Checks a delivery against any of the keys, in constant time. |
| `IReadOnlyDictionary<string, string> Sign(ReadOnlySpan<byte> body, WebhookKey key, DateTimeOffset timestamp, string? deliveryId = null)` | The headers that sign a body. Standard Webhooks, and schemes with `SignsId`, need `deliveryId`. |

### `WebhookSchemes`

`StandardWebhooks`, `Stripe`, `GitHub`, `Shopify`, `Slack`, `Mailgun` (stateless, safe to share), and
`Hmac(HmacSchemeOptions options)`. `MailgunSignature(key, timestamp, token)` returns the hex signature Mailgun would
send, for test bodies; `Mailgun.Sign` throws, because Mailgun signs inside the body. See
[Providers](flows/providers.md).

### `HmacSchemeOptions` (record)

| Property | Default | Meaning |
| --- | --- | --- |
| `SignatureHeader` | required | The header with the signature. |
| `Encoding` | `Hex` | `SignatureEncoding.Hex` or `Base64`. |
| `SignaturePrefix` | `""` | Text before the signature, such as `sha256=`. |
| `IdHeader` | `null` | Header with a unique delivery id. |
| `SignsId` | `false` | Whether the id is signed; needs `IdHeader`. |
| `TimestampHeader` | `null` | Header with Unix seconds; when set, it is signed and its window checked. |
| `Separator` | `.` | Follows the id and the timestamp in the signed content. |
| `SecretIsBase64` | `false` | Whether secrets are base64 rather than UTF-8 text. |
| `SecretPrefix` | `null` | Prefix dropped from base64 secrets, such as `whsec_`. |

### `WebhookKey`

| Member | What it does |
| --- | --- |
| `FromText(string secret)` | UTF-8 bytes of the secret as written. |
| `FromBase64(string secret, string? prefix = null)` | Base64 bytes after an optional prefix; throws `FormatException` when not base64. |
| `TryFromBase64(string? secret, string? prefix, out WebhookKey? key)` | The same, returning `false` instead of throwing. |
| `FromBytes(ReadOnlySpan<byte> bytes)` | A key from bytes you hold; copied. |
| `Bytes` | The key bytes. |
| `ToString()` | Always `WebhookKey(****)`. |

### `WebhookRequest`

`new WebhookRequest(IEnumerable<KeyValuePair<string, string>> headers, ReadOnlyMemory<byte> body)`. Header names match
in any case; repeated headers are joined with commas. `Header(name)` returns the trimmed value or `null`. `Body` is the
raw body.

### `WebhookVerification` (record)

| Member | Meaning |
| --- | --- |
| `IsValid` | Signed by one of the keys, and fresh. |
| `Failure` | A `WebhookFailure`, or `null` when valid. |
| `DeliveryId` | The provider's delivery id, or the signature when there is none; `null` when failed. |
| `Timestamp` | The signed time, for schemes that sign one. |
| `Valid(deliveryId, timestamp)`, `Failed(failure)` | Factories, for schemes of your own. |

### `WebhookFailure`

`NoKeys`, `MissingSignature`, `MalformedSignature`, `MissingId`, `MissingTimestamp`, `TimestampOutsideWindow`,
`SignatureMismatch`, `Replayed`, `BodyTooLarge`.

## MasonLab.Webhooks.Signatures.AspNetCore

### Registration

| Member | What it does |
| --- | --- |
| `services.AddWebhookSignatures(Action<WebhookSignaturesOptions>)` | Options (checked at start-up), in-memory distributed cache, `TimeProvider.System`, the default key source and replay guard, each only if not already registered. |
| `app.UseWebhookSignatures()` | The middleware. Call after `UseRouting()`. |
| `builder.RequireWebhookSignature(name)` | Marks an endpoint or group, and adds the fail-closed endpoint filter. |
| `[WebhookSignature(name)]` | Marks a controller, action or handler; as an MVC resource filter it also fails closed. |
| `context.GetWebhookVerification()` | The verification of the current request, or `null`. |

### `WebhookSignaturesOptions`

| Member | Default | Meaning |
| --- | --- | --- |
| `Tolerance` | 5 minutes | Timestamp window, both ways. The replay guard keeps ids for twice this. |
| `MaxBodyBytes` | 1 MiB | Larger bodies get 413. |
| `RejectReplays` | `true` | Use the replay guard. |
| `Add(name, scheme, secret, previousSecret?)` | | A provider with one or two secrets. |
| `AddWithKeySource(name, scheme)` | | A provider whose keys come from `IWebhookKeySource`. |

### Extension points

| Interface | Default | Replace it to |
| --- | --- | --- |
| `IWebhookKeySource` | keys from `Add` | load keys per tenant or from a vault. |
| `IWebhookReplayGuard` | `IDistributedCache`, read then write | claim ids atomically (the Redis or EF Core package). |
| `IWebhookSignatureFeature` | | read `Name` and `Verification` from `HttpContext.Features`. |

### Logging

Category `MasonLab.Webhooks.Signatures.AspNetCore.WebhookSignatureMiddleware`: event 1 refusal (warning, with the
`WebhookFailure`), 2 verified (debug), 3 claim released after a failed handler (information).

## MasonLab.Webhooks.Signatures.Redis

| Member | What it does |
| --- | --- |
| `services.AddWebhookRedisReplayGuard(configure?, connection?)` | Replaces the replay guard with `RedisWebhookReplayGuard`; the connection defaults to the registered `IConnectionMultiplexer`. |
| `RedisWebhookReplayGuard` | `SET NX PX` claims; releases with a compare-and-delete script. |
| `RedisWebhookReplayGuardOptions.KeyPrefix` | Default `masonlab-webhooks:`. |
| `RedisWebhookReplayGuardOptions.Database` | Default `-1`, the connection's default database. |

## MasonLab.Webhooks.Signatures.EntityFrameworkCore

| Member | What it does |
| --- | --- |
| `modelBuilder.AddWebhookDeliveries(table = "WebhookDeliveries", schema = null)` | Maps `WebhookDelivery`: key on name and delivery id, index on the expiry. |
| `services.AddWebhookEntityFrameworkReplayGuard<TContext>(configure?)` | Replaces the replay guard with `EntityFrameworkWebhookReplayGuard<TContext>` and adds the purge service. |
| `EntityFrameworkWebhookReplayGuard<TContext>` | Claims with an insert under the unique key; releases only its own claim. |
| `EntityFrameworkWebhookReplayGuard<TContext>.PurgeExpiredAsync()` | Deletes expired claims; returns how many. |
| `EntityFrameworkWebhookReplayGuardOptions.PurgeEvery` | Default one hour; `null` turns the background purge off. |
| `WebhookDelivery` | `Name` (at most 100), `DeliveryId` (at most 200, longer ids stored as `sha256:` and their hash), `Token`, `ExpiresAt` (UTC). |

Logging category `MasonLab.Webhooks.Signatures.EntityFrameworkCore.WebhookDeliveryPurgeService`: event 30 expired
claims deleted (debug), 31 purge failed, retried on the next run (warning).

---

Previous: [Send webhooks](flows/send-webhooks.md) · Next: [Troubleshooting and FAQ](troubleshooting.md)
