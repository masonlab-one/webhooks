namespace MasonLab.Webhooks.Signatures.AspNetCore;

/// <summary>Set on a request whose webhook signature verified; read it with <c>HttpContext.GetWebhookVerification()</c>.</summary>
public interface IWebhookSignatureFeature
{
    /// <summary>The registration that verified the delivery.</summary>
    string Name { get; }

    /// <summary>The outcome, with the delivery id and the signed timestamp.</summary>
    WebhookVerification Verification { get; }
}
