<p align="center"><img src="https://raw.githubusercontent.com/masonlab-one/webhooks/main/assets/logo.png" alt="MasonLab" width="96"></p>

# MasonLab.Webhooks.Signatures

[![CI](https://github.com/masonlab-one/webhooks/actions/workflows/ci.yml/badge.svg?branch=main)](https://github.com/masonlab-one/webhooks/actions/workflows/ci.yml)
[![NuGet](https://img.shields.io/nuget/vpre/MasonLab.Webhooks.Signatures?label=NuGet)](https://www.nuget.org/packages/MasonLab.Webhooks.Signatures)
[![NuGet ASP.NET Core](https://img.shields.io/nuget/vpre/MasonLab.Webhooks.Signatures.AspNetCore?label=NuGet%20ASP.NET%20Core)](https://www.nuget.org/packages/MasonLab.Webhooks.Signatures.AspNetCore)
[![NuGet Redis](https://img.shields.io/nuget/vpre/MasonLab.Webhooks.Signatures.Redis?label=NuGet%20Redis)](https://www.nuget.org/packages/MasonLab.Webhooks.Signatures.Redis)
[![NuGet EF Core](https://img.shields.io/nuget/vpre/MasonLab.Webhooks.Signatures.EntityFrameworkCore?label=NuGet%20EF%20Core)](https://www.nuget.org/packages/MasonLab.Webhooks.Signatures.EntityFrameworkCore)
[![.NET](https://img.shields.io/badge/.NET-10.0%20%7C%2011.0-512BD4)](https://dotnet.microsoft.com/)
[![License: MIT OR Apache-2.0](https://img.shields.io/badge/license-MIT%20OR%20Apache--2.0-blue)](https://github.com/masonlab-one/webhooks#licence)
[![Docs](https://img.shields.io/badge/docs-docs.masonlab.one-2563EB)](https://docs.masonlab.one/packages/webhooks/)

Check that a webhook really came from the provider, and sign the webhooks you send, with HMAC-SHA256.

Every provider signs webhooks a little differently: which headers, hex or base64, whether a timestamp and an id are
signed, and how the secret is written. Getting one detail wrong means either refusing real deliveries or accepting
forged ones. The usual mistakes are comparing signatures with `==` (a timing leak), checking a parsed body instead of
the raw bytes, no timestamp window, no replay check, and no way to rotate a secret without downtime.

| Package | What it does |
| --- | --- |
| `MasonLab.Webhooks.Signatures` | The schemes: verify and sign. No dependencies; works in any .NET app. |
| `MasonLab.Webhooks.Signatures.AspNetCore` | One attribute for controllers and minimal APIs that checks the raw body before model binding. |
| `MasonLab.Webhooks.Signatures.Redis` | An atomic replay guard in Redis, for apps that run on several instances. |
| `MasonLab.Webhooks.Signatures.EntityFrameworkCore` | The same atomic replay guard in your own database, through EF Core. |

```csharp
builder.Services.AddWebhookSignatures(options => options
    .Add("stripe", WebhookSchemes.Stripe, builder.Configuration["Stripe:WebhookSecret"]!)
    .Add("polar", WebhookSchemes.StandardWebhooks, builder.Configuration["Polar:WebhookSecret"]!));

app.UseRouting();
app.UseWebhookSignatures();

app.MapPost("/webhooks/polar", (PolarEvent payload) => Results.Ok())
    .RequireWebhookSignature("polar");

[ApiController, Route("webhooks/stripe")]
public sealed class StripeWebhookController : ControllerBase
{
    [HttpPost, WebhookSignature("stripe")]
    public IActionResult Post(StripeEvent payload) => Ok();
}
```

## Features

- **Built-in schemes:** [Standard Webhooks](https://www.standardwebhooks.com/) (Polar, Svix, Resend and others),
  Stripe, GitHub, Shopify, Slack and Mailgun, each tested against the provider's published example or format.
- **Your own scheme:** describe any header-based HMAC-SHA256 signature with `HmacSchemeOptions`, or implement
  `IWebhookSignatureScheme`.
- **Constant-time checks** over the raw body, with a timestamp window both ways (5 minutes by default).
- **Secret rotation:** a current and a previous secret, or any keys you load per request (per tenant, from a vault).
- **Replay guard:** each delivery id is accepted once; a delivery whose handler fails is released so the provider's
  retry gets through. The default keeps ids in `IDistributedCache`; with several instances, the Redis package claims
  them atomically (`SET NX` with an expiry), and the EF Core package with a unique row in your database.
- **Before model binding:** a middleware reads the raw body (up to 1 MiB by default), so a forged request never reaches
  your handler or your JSON parser. Refusals are RFC 9457 Problem Details.
- **Fails closed:** if `UseWebhookSignatures()` is missing, a guarded endpoint throws instead of running unverified.
- **Sign outgoing webhooks** with the same schemes, for your own webhooks feature or for tests.
- .NET 10 and 11; the core package is trimming and AOT safe.

## Install

```sh
dotnet add package MasonLab.Webhooks.Signatures.AspNetCore
# with several instances behind a load balancer, also:
dotnet add package MasonLab.Webhooks.Signatures.Redis
# or, to keep the claims in your own database through EF Core:
dotnet add package MasonLab.Webhooks.Signatures.EntityFrameworkCore
# or, outside ASP.NET Core:
dotnet add package MasonLab.Webhooks.Signatures
```

## Documentation

The [docs folder](https://github.com/masonlab-one/webhooks/tree/main/docs) walks through each flow, also on
[docs.masonlab.one](https://docs.masonlab.one/packages/webhooks/):
[getting started](https://github.com/masonlab-one/webhooks/blob/main/docs/getting-started.md),
[receiving webhooks](https://github.com/masonlab-one/webhooks/blob/main/docs/flows/receive-webhooks.md),
[providers](https://github.com/masonlab-one/webhooks/blob/main/docs/flows/providers.md),
[key rotation and tenants](https://github.com/masonlab-one/webhooks/blob/main/docs/flows/keys.md),
[replays and retries](https://github.com/masonlab-one/webhooks/blob/main/docs/flows/replays-and-retries.md),
[sending webhooks](https://github.com/masonlab-one/webhooks/blob/main/docs/flows/send-webhooks.md),
[API reference](https://github.com/masonlab-one/webhooks/blob/main/docs/reference.md) and
[troubleshooting](https://github.com/masonlab-one/webhooks/blob/main/docs/troubleshooting.md).

## Licence

Licensed under either of [MIT](https://github.com/masonlab-one/webhooks/blob/main/LICENSE-MIT) or
[Apache-2.0](https://github.com/masonlab-one/webhooks/blob/main/LICENSE-APACHE), at your option.
