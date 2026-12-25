namespace MasonLab.Webhooks.Signatures.AspNetCore;

/// <summary>The feature the middleware sets after a delivery verifies.</summary>
internal sealed record WebhookSignatureFeature(string Name, WebhookVerification Verification) : IWebhookSignatureFeature;
