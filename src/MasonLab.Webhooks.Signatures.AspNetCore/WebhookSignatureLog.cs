using Microsoft.Extensions.Logging;

namespace MasonLab.Webhooks.Signatures.AspNetCore;

/// <summary>Log lines; they never hold secrets, signatures or bodies.</summary>
internal static partial class WebhookSignatureLog
{
    [LoggerMessage(EventId = 1, Level = LogLevel.Warning, Message = "Webhook delivery to '{Name}' refused: {Failure}.")]
    public static partial void Refused(ILogger logger, string name, WebhookFailure failure);

    [LoggerMessage(EventId = 2, Level = LogLevel.Debug, Message = "Webhook delivery {DeliveryId} to '{Name}' verified.")]
    public static partial void Verified(ILogger logger, string name, string deliveryId);

    [LoggerMessage(EventId = 3, Level = LogLevel.Information, Message = "Webhook delivery {DeliveryId} to '{Name}' released for a retry after the handler failed.")]
    public static partial void Released(ILogger logger, string name, string deliveryId);
}
