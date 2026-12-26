# Changelog

All notable changes to this project are recorded here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and versions follow
[Semantic Versioning](https://semver.org/spec/v2.0.0.html). From 1.0.0 on, a breaking change to the public API (tracked
in `PublicAPI.*.txt`) needs a new major version. All packages in this repository share one version.

## [Unreleased]

## [0.2.0] - 2026-12-26

### Added

- `MasonLab.Webhooks.Signatures.EntityFrameworkCore`: an atomic replay guard in your own database through any
  relational EF Core provider. `modelBuilder.AddWebhookDeliveries()`, `AddWebhookEntityFrameworkReplayGuard<TContext>()`,
  `EntityFrameworkWebhookReplayGuard<TContext>` (claims with an insert under a unique key, token-checked release,
  `PurgeExpiredAsync`), `EntityFrameworkWebhookReplayGuardOptions.PurgeEvery` and `WebhookDelivery`.
- `WebhookSchemes.Mailgun`, which reads the signature from the body of JSON and form-encoded Mailgun webhooks, and
  `WebhookSchemes.MailgunSignature` to build signed test bodies.

## [0.1.0] - 2026-12-25

### Added

- `MasonLab.Webhooks.Signatures`, targeting .NET 10 and 11: `IWebhookSignatureScheme` with built-in schemes in
  `WebhookSchemes` (Standard Webhooks, Stripe, GitHub, Shopify, Slack, and `Hmac(HmacSchemeOptions)` for your own),
  `WebhookKey`, `WebhookRequest`, `WebhookVerification`, `WebhookFailure` and `SignatureEncoding`.
- `MasonLab.Webhooks.Signatures.AspNetCore`: `AddWebhookSignatures`, `UseWebhookSignatures`,
  `[WebhookSignature("name")]` for controllers and minimal APIs, `RequireWebhookSignature("name")`,
  `HttpContext.GetWebhookVerification()`, `IWebhookKeySource`, `IWebhookReplayGuard` and `WebhookSignaturesOptions`.
- `MasonLab.Webhooks.Signatures.Redis`: `AddWebhookRedisReplayGuard`, `RedisWebhookReplayGuard` (atomic `SET NX`
  claims, token-checked release) and `RedisWebhookReplayGuardOptions`.
