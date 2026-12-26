using Microsoft.AspNetCore.Mvc.Filters;

namespace MasonLab.Webhooks.Signatures.AspNetCore;

/// <summary>
/// Marks a controller, an action or a minimal API handler as a webhook receiver whose deliveries must carry a valid
/// signature for the registration named <see cref="Name"/>. The check runs in <c>UseWebhookSignatures()</c>, before
/// model binding. On a controller the attribute also refuses to run the action when that middleware is missing.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = false)]
public sealed class WebhookSignatureAttribute : Attribute, IAsyncResourceFilter
{
    /// <summary>Requires a signature valid for registration <paramref name="name"/>.</summary>
    /// <param name="name">The name given to <see cref="WebhookSignaturesOptions.Add(string, IWebhookSignatureScheme, string, string?)"/>.</param>
    public WebhookSignatureAttribute(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        Name = name;
    }

    /// <summary>The registration whose keys and scheme verify the delivery.</summary>
    public string Name { get; }

    /// <inheritdoc />
    public Task OnResourceExecutionAsync(ResourceExecutingContext context, ResourceExecutionDelegate next)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(next);
        WebhookSignatureGuard.EnsureVerified(context.HttpContext, Name);
        return next();
    }
}
