using Microsoft.AspNetCore.Http;

namespace MasonLab.Webhooks.Signatures.AspNetCore;

/// <summary>Stops a handler from running unverified when <c>UseWebhookSignatures()</c> was left out of the pipeline.</summary>
internal static class WebhookSignatureGuard
{
    public static void EnsureVerified(HttpContext context, string name)
    {
        if (context.Features.Get<IWebhookSignatureFeature>() is not { } feature || !string.Equals(feature.Name, name, StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                $"The endpoint requires webhook signature '{name}', but no verified delivery reached it. " +
                "Call app.UseWebhookSignatures() after UseRouting and before the endpoints.");
        }
    }
}
