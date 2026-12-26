# Receive webhooks

_Step 2 of 8 in the [reading order](../README.md#reading-order)._

## What happens to a delivery

```mermaid
flowchart TD
    A[Request arrives] --> B[UseRouting picks the endpoint]
    B --> C{Endpoint has WebhookSignature?}
    C -- no --> Z[Endpoint runs as usual]
    C -- yes --> D[Read the raw body, up to MaxBodyBytes]
    D -- too large --> R413[413 Problem Details]
    D --> E[Load the keys for this name]
    E --> F[Scheme verifies signature and timestamp]
    F -- fails --> R401[401 Problem Details]
    F -- valid --> G{Delivery id seen before?}
    G -- yes --> R401
    G -- no --> H[Rewind body, set the verification on the request]
    H --> I[Model binding and your handler]
    I -- 5xx or exception --> J[Release the delivery id so a retry gets through]
```

## Why a middleware and not a filter

Signatures are computed over the exact bytes the provider sent. Minimal API endpoint filters and MVC action filters
run after the body has been read and bound, so they can't see those bytes reliably. The middleware reads the body
first, keeps it buffered and rewinds it, so model binding still works.

That is also why the attribute is only a marker for the middleware. On its own it checks that the middleware has
verified the request, and throws `InvalidOperationException` if it hasn't. A guarded endpoint never runs unverified
because someone forgot `UseWebhookSignatures()`.

## Reading the raw body yourself

After binding, the body stream is at its end. It stays buffered, so rewind it before reading:

```csharp
app.MapPost("/webhooks/polar", async (HttpContext context) =>
{
    context.Request.Body.Position = 0;
    using var reader = new StreamReader(context.Request.Body);
    var json = await reader.ReadToEndAsync(context.RequestAborted);
    return Results.Ok();
}).RequireWebhookSignature("polar");
```

## What your handler can read

`HttpContext.GetWebhookVerification()` returns the `WebhookVerification` for the request:

- `DeliveryId`: the provider's delivery id, or the signature when the provider sends none. Use it as your
  idempotency key when you store the event.
- `Timestamp`: when the provider signed it, for schemes that sign a time.

## Refusals

| Status | When | `WebhookFailure` in the log |
| --- | --- | --- |
| 401 | No signature, unreadable signature, wrong key, missing id or timestamp, outside the window, replay, no keys | every other value |
| 413 | Body larger than `MaxBodyBytes` | `BodyTooLarge` |

The response is a Problem Details body with a fixed title. The reason is not sent to the caller, so an attacker
learns nothing; it is logged at warning level with the registration name.

---

Previous: [Getting started](../getting-started.md) · Next: [Providers](providers.md)
