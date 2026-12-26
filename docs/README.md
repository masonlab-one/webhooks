# MasonLab.Webhooks documentation

How the webhook packages check incoming deliveries and sign outgoing ones. The project
[README](https://github.com/masonlab-one/webhooks#readme) has the short pitch.

## Packages

| Package | Use it when |
| --- | --- |
| `MasonLab.Webhooks.Signatures` | You verify or sign outside ASP.NET Core: a queue consumer, a function, a test, a sender. |
| `MasonLab.Webhooks.Signatures.AspNetCore` | You receive webhooks in an ASP.NET Core app, with controllers or minimal APIs. |
| `MasonLab.Webhooks.Signatures.Redis` | That app runs on more than one instance and you use Redis. |
| `MasonLab.Webhooks.Signatures.EntityFrameworkCore` | That app runs on more than one instance and keeps its data through EF Core. |

The ASP.NET Core package depends on the core package, and the Redis and EF Core packages on the ASP.NET Core one, so
installing one brings what it needs.

## Reading order

New to the packages? Read [Getting started](getting-started.md) first. Every page ends with links to the previous and
next page in this order.

| Step | Page | What it covers |
| --- | --- | --- |
| 1 | [Getting started](getting-started.md) | Install, register a provider, guard one endpoint. |
| 2 | [Receive webhooks](flows/receive-webhooks.md) | What happens to a delivery, step by step, for minimal APIs and controllers. |
| 3 | [Providers](flows/providers.md) | The built-in schemes, how each writes its secret, and schemes of your own. |
| 4 | [Keys: rotation and tenants](flows/keys.md) | Two secrets during a rotation, and keys loaded per request. |
| 5 | [Replays and retries](flows/replays-and-retries.md) | The timestamp window, the replay guard, and provider retries. |
| 6 | [Send webhooks](flows/send-webhooks.md) | Signing the webhooks your own app sends. |
| 7 | [API reference](reference.md) | Every public type and setting. |
| 8 | [Troubleshooting and FAQ](troubleshooting.md) | Refusals that surprise people, and common questions. |

## Terms

- **Delivery:** one HTTP request a provider sends to your endpoint.
- **Scheme:** how one provider signs: which headers, what is signed, how the signature and the secret are written.
- **Delivery id:** the id that names a delivery, used to accept it once. The provider's own id where it sends one,
  otherwise the signature.
- **Registration:** a name (such as `stripe`) tied to a scheme and its keys, used by the attribute.
