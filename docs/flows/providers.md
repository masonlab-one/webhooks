# Providers

_Step 3 of 8 in the [reading order](../README.md#reading-order)._

## Built-in schemes

| Scheme | Used by | Signature header | Signed content | Delivery id | Secret |
| --- | --- | --- | --- | --- | --- |
| `WebhookSchemes.StandardWebhooks` | Polar, Svix, Resend, others | `webhook-signature: v1,<base64>` | `id.timestamp.body` | `webhook-id` | `whsec_` + base64 |
| `WebhookSchemes.Stripe` | Stripe | `Stripe-Signature: t=..,v1=<hex>` | `timestamp.body` | the signature | text, as written |
| `WebhookSchemes.GitHub` | GitHub | `X-Hub-Signature-256: sha256=<hex>` | body | `X-GitHub-Delivery` | text |
| `WebhookSchemes.Shopify` | Shopify | `X-Shopify-Hmac-Sha256: <base64>` | body | `X-Shopify-Webhook-Id` | text |
| `WebhookSchemes.Slack` | Slack | `X-Slack-Signature: v0=<hex>` | `v0:timestamp:body` | the signature | text |

`KeyFromSecret` on each scheme reads the secret the way that provider writes it. Stripe's secret also starts with
`whsec_`, but Stripe uses the whole text as the key, while Standard Webhooks decodes the base64 after the prefix.

GitHub and Shopify sign no timestamp, so the window can't apply; only the replay guard stops an old delivery from being
sent again.

## A scheme of your own

Many services sign with HMAC-SHA256 in a header. Describe yours with `HmacSchemeOptions`:

```csharp
var acme = WebhookSchemes.Hmac(new HmacSchemeOptions
{
    SignatureHeader = "X-Acme-Signature",
    SignaturePrefix = "sha256=",
    Encoding = SignatureEncoding.Hex,
    IdHeader = "X-Acme-Delivery",
    SignsId = true,
    TimestampHeader = "X-Acme-Timestamp",
    Separator = ".",
});

options.Add("acme", acme, builder.Configuration["Acme:WebhookSecret"]!);
```

The signed content is the id (when `SignsId`), then the timestamp (when `TimestampHeader` is set), each followed by
`Separator`, then the raw body. Set `SecretIsBase64` and `SecretPrefix` when secrets are written as base64.

For anything else (a signature inside the body, RSA, several headers), implement `IWebhookSignatureScheme`. Use
`CryptographicOperations.FixedTimeEquals` to compare signatures.

## Asymmetric signatures

Standard Webhooks also defines `v1a` (ed25519) signatures. They are skipped, not checked; a delivery that carries only
`v1a` entries is refused as `MalformedSignature`.

---

Previous: [Receive webhooks](receive-webhooks.md) · Next: [Keys: rotation and tenants](keys.md)
