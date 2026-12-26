namespace MasonLab.Webhooks.Signatures;

/// <summary>The built-in schemes. Each is stateless and safe to share.</summary>
public static class WebhookSchemes
{
    /// <summary>
    /// Standard Webhooks (Polar, Svix, Resend and others): <c>webhook-id</c>, <c>webhook-timestamp</c> and
    /// <c>webhook-signature: v1,&lt;base64&gt;</c> over <c>id.timestamp.body</c>; secrets <c>whsec_</c> plus base64.
    /// </summary>
    public static IWebhookSignatureScheme StandardWebhooks { get; } = new StandardWebhooksScheme();

    /// <summary>Stripe: <c>Stripe-Signature: t=…,v1=&lt;hex&gt;</c> over <c>t.body</c>; the secret used as written.</summary>
    public static IWebhookSignatureScheme Stripe { get; } = new StripeScheme();

    /// <summary>
    /// GitHub: <c>X-Hub-Signature-256: sha256=&lt;hex&gt;</c> over the body; <c>X-GitHub-Delivery</c> is the delivery id.
    /// GitHub sends no timestamp, so only the delivery id guards against replays.
    /// </summary>
    public static IWebhookSignatureScheme GitHub { get; } = new HmacScheme(new HmacSchemeOptions
    {
        SignatureHeader = "X-Hub-Signature-256",
        SignaturePrefix = "sha256=",
        IdHeader = "X-GitHub-Delivery",
    });

    /// <summary>
    /// Shopify: <c>X-Shopify-Hmac-Sha256: &lt;base64&gt;</c> over the body; <c>X-Shopify-Webhook-Id</c> is the delivery
    /// id. Shopify sends no signed timestamp, so only the delivery id guards against replays.
    /// </summary>
    public static IWebhookSignatureScheme Shopify { get; } = new HmacScheme(new HmacSchemeOptions
    {
        SignatureHeader = "X-Shopify-Hmac-Sha256",
        Encoding = SignatureEncoding.Base64,
        IdHeader = "X-Shopify-Webhook-Id",
    });

    /// <summary>Slack: <c>X-Slack-Signature: v0=&lt;hex&gt;</c> over <c>v0:timestamp:body</c>, with <c>X-Slack-Request-Timestamp</c>.</summary>
    public static IWebhookSignatureScheme Slack { get; } = new SlackScheme();

    /// <summary>
    /// Mailgun: the signature sits in the body, as <c>signature.timestamp</c>, <c>signature.token</c> and
    /// <c>signature.signature</c> in JSON webhooks or as form fields in legacy ones. It is the hex HMAC-SHA256 of the
    /// timestamp followed by the token, under the webhook signing key as written; the token is the delivery id. Mailgun
    /// does not sign the event data. <see cref="IWebhookSignatureScheme.Sign"/> throws for this scheme; use
    /// <see cref="MailgunSignature"/> to build a signed test body.
    /// </summary>
    public static IWebhookSignatureScheme Mailgun { get; } = new MailgunScheme();

    /// <summary>The hex signature Mailgun would send with <paramref name="timestamp"/> and <paramref name="token"/>.</summary>
    /// <param name="key">The webhook signing key.</param>
    /// <param name="timestamp">The Unix seconds, as text.</param>
    /// <param name="token">The random token, which names the delivery.</param>
    /// <returns>The lower-case hex signature.</returns>
    public static string MailgunSignature(WebhookKey key, string timestamp, string token) => MailgunScheme.Signature(key, timestamp, token);

    /// <summary>A header-based HMAC-SHA256 scheme of your own.</summary>
    /// <param name="options">Where the signature sits and what is signed.</param>
    /// <returns>The scheme.</returns>
    public static IWebhookSignatureScheme Hmac(HmacSchemeOptions options) => new HmacScheme(options);
}
