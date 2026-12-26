using System.Net;
using MasonLab.Webhooks.Signatures.AspNetCore;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using StackExchange.Redis;

namespace MasonLab.Webhooks.Signatures.Redis.Tests;

public sealed class AspNetCoreRedisTests(RedisFixture redis) : IClassFixture<RedisFixture>
{
    private const string Secret = "github-test-secret";
    private const string Body = """{"action":"opened"}""";

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Two_instances_accept_a_delivery_only_once()
    {
        await using var connection = await redis.ConnectAsync();
        await using var first = await StartAsync(connection);
        await using var second = await StartAsync(connection);
        var deliveryId = Guid.NewGuid().ToString();

        var responses = await Task.WhenAll(
            first.GetTestClient().SendAsync(Signed(deliveryId), Cancel),
            second.GetTestClient().SendAsync(Signed(deliveryId), Cancel));

        Assert.Single(responses, response => response.StatusCode == HttpStatusCode.OK);
        Assert.Single(responses, response => response.StatusCode == HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Replaces_the_default_guard_whichever_is_registered_first()
    {
        await using var connection = await redis.ConnectAsync();
        var services = new ServiceCollection();
        services.AddWebhookRedisReplayGuard(connection: _ => connection);
        services.AddWebhookSignatures(options => options.Add("github", WebhookSchemes.GitHub, Secret));
        await using var provider = services.BuildServiceProvider();

        Assert.IsType<RedisWebhookReplayGuard>(provider.GetRequiredService<IWebhookReplayGuard>());
    }

    private static async Task<WebApplication> StartAsync(IConnectionMultiplexer connection)
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseTestServer();
        builder.Services.AddSingleton(connection);
        builder.Services.AddWebhookSignatures(options => options.Add("github", WebhookSchemes.GitHub, Secret));
        builder.Services.AddWebhookRedisReplayGuard(options => options.KeyPrefix = "it:");
        var app = builder.Build();
        app.UseRouting();
        app.UseWebhookSignatures();
        app.MapPost("/github", () => Results.Ok()).RequireWebhookSignature("github");
        await app.StartAsync(Cancel);
        return app;
    }

    private static HttpRequestMessage Signed(string deliveryId)
    {
        var body = System.Text.Encoding.UTF8.GetBytes(Body);
        var headers = WebhookSchemes.GitHub.Sign(body, WebhookSchemes.GitHub.KeyFromSecret(Secret), DateTimeOffset.UtcNow, deliveryId);
        var request = new HttpRequestMessage(HttpMethod.Post, "/github") { Content = new ByteArrayContent(body) };
        foreach (var (name, value) in headers)
        {
            request.Headers.TryAddWithoutValidation(name, value);
        }

        return request;
    }
}
