# Getting started

_Step 1 of 8 in the [reading order](README.md#reading-order)._

## 1. Install

```sh
dotnet add package MasonLab.Webhooks.Signatures.AspNetCore
```

## 2. Register each provider

Give each provider a name, its scheme and the secret from its dashboard. Keep secrets in configuration or a secret
store, never in code.

```csharp
using MasonLab.Webhooks.Signatures;

builder.Services.AddWebhookSignatures(options => options
    .Add("stripe", WebhookSchemes.Stripe, builder.Configuration["Stripe:WebhookSecret"]!)
    .Add("github", WebhookSchemes.GitHub, builder.Configuration["GitHub:WebhookSecret"]!));
```

## 3. Add the middleware after routing

```csharp
var app = builder.Build();
app.UseRouting();
app.UseWebhookSignatures();
```

It must come after `UseRouting()`, so it can see which endpoint the request is for, and before the endpoints run.
With `WebApplication`, routing runs first by itself, but calling `UseRouting()` makes the order plain.

## 4. Guard the endpoint

A minimal API:

```csharp
app.MapPost("/webhooks/github", (GitHubPush push, HttpContext context) =>
{
    var deliveryId = context.GetWebhookVerification()!.DeliveryId;
    return Results.Ok();
}).RequireWebhookSignature("github");
```

A controller action:

```csharp
[ApiController, Route("webhooks/stripe")]
public sealed class StripeWebhookController : ControllerBase
{
    [HttpPost, WebhookSignature("stripe")]
    public IActionResult Post(StripeEvent payload) => Ok();
}
```

The attribute also works on a minimal API handler (`[WebhookSignature("github")]` on the lambda), but
`RequireWebhookSignature` adds the fail-closed check too, so prefer it there.

## 5. Try it

A request without a valid signature now gets `401` with a Problem Details body, and your handler never runs. Send a
signed one from a test with the scheme's `Sign` method:

```csharp
var key = WebhookSchemes.GitHub.KeyFromSecret("test-secret");
var body = """{"ref":"refs/heads/main"}"""u8.ToArray();
var headers = WebhookSchemes.GitHub.Sign(body, key, DateTimeOffset.UtcNow, deliveryId: Guid.NewGuid().ToString());
```

## Without ASP.NET Core

Install `MasonLab.Webhooks.Signatures` and call the scheme yourself:

```csharp
var scheme = WebhookSchemes.StandardWebhooks;
var request = new WebhookRequest(headers, body); // headers as name/value pairs, body as the raw bytes
var result = scheme.Verify(request, [scheme.KeyFromSecret(secret)], timeProvider.GetUtcNow(), TimeSpan.FromMinutes(5));
if (!result.IsValid)
{
    // result.Failure says why
}
```

---

Next: [Receive webhooks](flows/receive-webhooks.md)
