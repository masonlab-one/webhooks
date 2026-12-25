namespace MasonLab.Webhooks.Signatures.Redis;

/// <summary>Settings for <see cref="RedisWebhookReplayGuard"/>.</summary>
public sealed class RedisWebhookReplayGuardOptions
{
    /// <summary>The start of every key, so several apps can share one Redis. Default <c>masonlab-webhooks:</c>.</summary>
    public string KeyPrefix { get; set; } = "masonlab-webhooks:";

    /// <summary>The Redis database number; <c>-1</c> (the default) uses the connection's default database.</summary>
    public int Database { get; set; } = -1;
}
