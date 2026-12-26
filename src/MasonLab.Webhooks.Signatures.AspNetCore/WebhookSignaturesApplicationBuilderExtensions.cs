using MasonLab.Webhooks.Signatures.AspNetCore;

namespace Microsoft.AspNetCore.Builder;

/// <summary>Adds webhook signature verification to the request pipeline.</summary>
public static class WebhookSignaturesApplicationBuilderExtensions
{
    /// <summary>
    /// Verifies deliveries to endpoints marked with <see cref="WebhookSignatureAttribute"/> or
    /// <c>RequireWebhookSignature</c>. Place it after <c>UseRouting</c> (implicit in minimal hosting) and before
    /// authentication-free webhook endpoints run.
    /// </summary>
    /// <param name="app">The application.</param>
    /// <returns>The application, for chaining.</returns>
    public static IApplicationBuilder UseWebhookSignatures(this IApplicationBuilder app)
    {
        ArgumentNullException.ThrowIfNull(app);
        return app.UseMiddleware<WebhookSignatureMiddleware>();
    }
}
