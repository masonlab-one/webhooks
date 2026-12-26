using MasonLab.Webhooks.Signatures;
using MasonLab.Webhooks.Signatures.AspNetCore;

namespace Microsoft.AspNetCore.Http;

/// <summary>Reads the verified delivery inside a handler.</summary>
public static class WebhookSignaturesHttpContextExtensions
{
    /// <summary>The verification of this request's delivery, or <see langword="null"/> when none was verified.</summary>
    /// <param name="context">The request.</param>
    /// <returns>The outcome, with the delivery id to store for idempotency.</returns>
    public static WebhookVerification? GetWebhookVerification(this HttpContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        return context.Features.Get<IWebhookSignatureFeature>()?.Verification;
    }
}
