# Send webhooks

_Step 6 of 8 in the [reading order](../README.md#reading-order)._

Every scheme can sign as well as verify, so your app can send webhooks your customers can check with any Standard
Webhooks library.

```csharp
using MasonLab.Webhooks.Signatures;

public sealed class WebhookSender(HttpClient http, TimeProvider time)
{
    private static readonly IWebhookSignatureScheme Scheme = WebhookSchemes.StandardWebhooks;

    public async Task SendAsync(Uri endpoint, string secret, string eventId, byte[] body, CancellationToken cancellationToken)
    {
        var headers = Scheme.Sign(body, Scheme.KeyFromSecret(secret), time.GetUtcNow(), deliveryId: eventId);
        using var request = new HttpRequestMessage(HttpMethod.Post, endpoint) { Content = new ByteArrayContent(body) };
        request.Content.Headers.ContentType = new("application/json");
        foreach (var (name, value) in headers)
        {
            request.Headers.TryAddWithoutValidation(name, value);
        }

        using var response = await http.SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();
    }
}
```

Tips for a sender:

- Make secrets with 24 to 64 random bytes, written as `whsec_` plus base64:
  `"whsec_" + Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))`.
- Keep the delivery id the same across retries of one event, so receivers can drop duplicates.
- Sign the exact bytes you send; don't serialize twice.
- To rotate, sign with the new secret and tell customers, who verify with both until they switch.

---

Previous: [Replays and retries](replays-and-retries.md) · Next: [API reference](../reference.md)
