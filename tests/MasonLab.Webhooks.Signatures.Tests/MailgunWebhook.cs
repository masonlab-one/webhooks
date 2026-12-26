using System.Text.Json.Serialization;

namespace MasonLab.Webhooks.Signatures.Tests;

public sealed record MailgunWebhook([property: JsonPropertyName("event-data")] MailgunEventData EventData);
