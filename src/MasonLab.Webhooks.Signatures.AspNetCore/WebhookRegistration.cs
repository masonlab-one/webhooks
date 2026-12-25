namespace MasonLab.Webhooks.Signatures.AspNetCore;

/// <summary>One named receiver: its scheme and, unless a key source supplies them, its keys.</summary>
internal sealed record WebhookRegistration(IWebhookSignatureScheme Scheme, IReadOnlyList<WebhookKey> Keys);
