using Microsoft.AspNetCore.Http;

namespace MasonLab.Webhooks.Signatures.AspNetCore;

/// <summary>The minimal API counterpart of the attribute's guard, added by <c>RequireWebhookSignature</c>.</summary>
internal sealed class WebhookSignatureEndpointFilter(string name) : IEndpointFilter
{
    public ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        WebhookSignatureGuard.EnsureVerified(context.HttpContext, name);
        return next(context);
    }
}
