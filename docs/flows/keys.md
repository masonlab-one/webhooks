# Keys: rotation and tenants

_Step 4 of 8 in the [reading order](../README.md#reading-order)._

## Rotating a secret

Most providers let you roll a secret while the old one still works for a while. Pass both:

```csharp
options.Add("stripe", WebhookSchemes.Stripe,
    secret: configuration["Stripe:WebhookSecret"]!,
    previousSecret: configuration["Stripe:PreviousWebhookSecret"]);
```

A delivery signed with either key verifies. Remove the previous secret once the provider stops using it. During its
own rotation a provider may also send several signatures in one header (Stripe repeats `v1=`, Standard Webhooks lists
entries separated by spaces); any one that matches is enough.

## Keys per tenant, or from a vault

When each customer connects their own account, the key depends on the request. Register the name without a secret
and provide an `IWebhookKeySource`:

```csharp
options.AddWithKeySource("shopify", WebhookSchemes.Shopify);
builder.Services.AddSingleton<IWebhookKeySource, ShopKeySource>();

public sealed class ShopKeySource(IShopStore shops) : IWebhookKeySource
{
    public async ValueTask<IReadOnlyList<WebhookKey>> GetKeysAsync(
        string name, IWebhookSignatureScheme scheme, HttpContext context, CancellationToken cancellationToken)
    {
        var domain = context.Request.Headers["X-Shopify-Shop-Domain"].ToString();
        var shop = await shops.FindAsync(domain, cancellationToken);
        return shop is null ? [] : [scheme.KeyFromSecret(shop.WebhookSecret)];
    }
}
```

The key source runs after the body is read and before the signature is checked. Read only headers or the route to
find the tenant; the body is not verified yet. Returning no keys refuses the delivery as `NoKeys`.

Your key source replaces the built-in one for every name. To keep the secrets registered with `Add` for other names,
look them up in your own configuration in the same class.

## Secrets written two ways

If a provider changed how it writes secrets, `WebhookKey.TryFromBase64` reads a secret without throwing, so you can
offer both readings during the change:

```csharp
List<WebhookKey> keys = [WebhookKey.FromText(secret)];
if (WebhookKey.TryFromBase64(secret, "whsec_", out var decoded))
{
    keys.Add(decoded);
}
```

`WebhookKey.ToString()` never shows the key, so keys are safe in logs.

---

Previous: [Providers](providers.md) · Next: [Replays and retries](replays-and-retries.md)
