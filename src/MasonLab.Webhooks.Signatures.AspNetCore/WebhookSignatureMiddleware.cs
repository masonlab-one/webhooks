using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace MasonLab.Webhooks.Signatures.AspNetCore;

/// <summary>
/// Verifies deliveries to endpoints that carry <see cref="WebhookSignatureAttribute"/>, after routing and before model
/// binding, then rewinds the body so binding reads it as usual.
/// </summary>
internal sealed class WebhookSignatureMiddleware(
    RequestDelegate next,
    IOptions<WebhookSignaturesOptions> options,
    IWebhookKeySource keySource,
    IWebhookReplayGuard replayGuard,
    TimeProvider timeProvider,
    ILogger<WebhookSignatureMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext context)
    {
        if (context.GetEndpoint()?.Metadata.GetMetadata<WebhookSignatureAttribute>() is not { } required)
        {
            await next(context).ConfigureAwait(false);
            return;
        }

        var settings = options.Value;
        if (!settings.Registrations.TryGetValue(required.Name, out var registration))
        {
            throw new InvalidOperationException(
                $"No webhook signature registration named '{required.Name}'. Add it in AddWebhookSignatures(options => options.Add(...)).");
        }

        var body = await ReadBodyAsync(context, settings.MaxBodyBytes).ConfigureAwait(false);
        if (body is null)
        {
            await RefuseAsync(context, required.Name, WebhookFailure.BodyTooLarge).ConfigureAwait(false);
            return;
        }

        var keys = await keySource.GetKeysAsync(required.Name, registration.Scheme, context, context.RequestAborted).ConfigureAwait(false);
        var request = new WebhookRequest(
            context.Request.Headers.Select(header => KeyValuePair.Create(header.Key, header.Value.ToString())), body);
        var verification = registration.Scheme.Verify(request, keys, timeProvider.GetUtcNow(), settings.Tolerance);
        if (!verification.IsValid)
        {
            await RefuseAsync(context, required.Name, verification.Failure!.Value).ConfigureAwait(false);
            return;
        }

        var deliveryId = verification.DeliveryId!;
        if (settings.RejectReplays
            && !await replayGuard.TryClaimAsync(required.Name, deliveryId, settings.Tolerance * 2, context.RequestAborted).ConfigureAwait(false))
        {
            await RefuseAsync(context, required.Name, WebhookFailure.Replayed).ConfigureAwait(false);
            return;
        }

        WebhookSignatureLog.Verified(logger, required.Name, deliveryId);
        context.Features.Set<IWebhookSignatureFeature>(new WebhookSignatureFeature(required.Name, verification));
        context.Request.Body.Position = 0;
        var handled = false;
        try
        {
            await next(context).ConfigureAwait(false);
            handled = context.Response.StatusCode < StatusCodes.Status500InternalServerError;
        }
        finally
        {
            if (settings.RejectReplays && !handled)
            {
                // The provider will retry a failed delivery; that retry must not look like a replay.
                await replayGuard.ReleaseAsync(required.Name, deliveryId, CancellationToken.None).ConfigureAwait(false);
                WebhookSignatureLog.Released(logger, required.Name, deliveryId);
            }
        }
    }

    private static async Task<byte[]?> ReadBodyAsync(HttpContext context, long limit)
    {
        if (context.Request.ContentLength > limit)
        {
            return null;
        }

        context.Request.EnableBuffering();
        using var buffer = new MemoryStream();
        var chunk = new byte[16 * 1024];
        int read;
        while ((read = await context.Request.Body.ReadAsync(chunk, context.RequestAborted).ConfigureAwait(false)) > 0)
        {
            if (buffer.Length + read > limit)
            {
                return null;
            }

            await buffer.WriteAsync(chunk.AsMemory(0, read), context.RequestAborted).ConfigureAwait(false);
        }

        return buffer.ToArray();
    }

    private Task RefuseAsync(HttpContext context, string name, WebhookFailure failure)
    {
        WebhookSignatureLog.Refused(logger, name, failure);
        var status = failure == WebhookFailure.BodyTooLarge ? StatusCodes.Status413PayloadTooLarge : StatusCodes.Status401Unauthorized;
        var title = failure == WebhookFailure.BodyTooLarge ? "Webhook body too large" : "Webhook signature not valid";
        return TypedResults.Problem(title: title, statusCode: status).ExecuteAsync(context);
    }
}
