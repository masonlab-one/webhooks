using Microsoft.AspNetCore.Http;
using MasonLab.Webhooks.Signatures.AspNetCore;

namespace Microsoft.AspNetCore.Builder;

/// <summary>Marks endpoints as webhook receivers.</summary>
public static class WebhookSignaturesEndpointConventionBuilderExtensions
{
    /// <summary>
    /// Requires a delivery signed for registration <paramref name="name"/>, and refuses to run the handler when
    /// <c>UseWebhookSignatures()</c> is missing from the pipeline.
    /// </summary>
    /// <typeparam name="TBuilder">The endpoint builder.</typeparam>
    /// <param name="builder">The endpoint, such as the result of <c>MapPost</c>.</param>
    /// <param name="name">The registration name.</param>
    /// <returns>The builder, for chaining.</returns>
    public static TBuilder RequireWebhookSignature<TBuilder>(this TBuilder builder, string name)
        where TBuilder : IEndpointConventionBuilder
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.WithMetadata(new WebhookSignatureAttribute(name));
        builder.AddEndpointFilter(new WebhookSignatureEndpointFilter(name));
        return builder;
    }
}
