using System.Net;
using System.Text;
using MasonLab.Webhooks.Signatures.AspNetCore;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace MasonLab.Webhooks.Signatures.EntityFrameworkCore.Tests;

public sealed class AspNetCoreEntityFrameworkTests(PostgreSqlFixture database) : IClassFixture<PostgreSqlFixture>
{
    private const string Secret = "github-test-secret";
    private const string Body = """{"action":"opened"}""";

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Two_instances_accept_a_delivery_only_once()
    {
        database.Require();
        await using var first = await StartAsync();
        await using var second = await StartAsync();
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
        database.Require();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDbContext<TestDbContext>(database.Configure);
        services.AddWebhookEntityFrameworkReplayGuard<TestDbContext>();
        services.AddWebhookSignatures(options => options.Add("github", WebhookSchemes.GitHub, Secret));
        await using var provider = services.BuildServiceProvider();

        Assert.IsType<EntityFrameworkWebhookReplayGuard<TestDbContext>>(provider.GetRequiredService<IWebhookReplayGuard>());
        Assert.Single(provider.GetServices<IHostedService>());
    }

    [Fact]
    public async Task The_background_service_deletes_expired_claims()
    {
        database.Require();
        var name = "bg-" + Guid.NewGuid().ToString("N")[..8];
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDbContext<TestDbContext>(database.Configure);
        services.AddWebhookEntityFrameworkReplayGuard<TestDbContext>(options => options.PurgeEvery = TimeSpan.FromMilliseconds(100));
        await using var provider = services.BuildServiceProvider();
        await using (var context = database.CreateContext())
        {
            context.Add(new WebhookDelivery { Name = name, DeliveryId = "old", Token = new string('a', 32), ExpiresAt = DateTime.UtcNow.AddMinutes(-1) });
            await context.SaveChangesAsync(Cancel);
        }

        var service = provider.GetRequiredService<IHostedService>();
        await service.StartAsync(Cancel);
        try
        {
            var deadline = DateTime.UtcNow.AddSeconds(10);
            while (DateTime.UtcNow < deadline && await CountAsync(name) > 0)
            {
                await Task.Delay(100, Cancel);
            }
        }
        finally
        {
            await service.StopAsync(Cancel);
        }

        Assert.Equal(0, await CountAsync(name));
    }

    [Fact]
    public async Task No_background_service_runs_when_the_purge_is_turned_off()
    {
        database.Require();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDbContext<TestDbContext>(database.Configure);
        services.AddWebhookEntityFrameworkReplayGuard<TestDbContext>(options => options.PurgeEvery = null);
        await using var provider = services.BuildServiceProvider();
        var service = (BackgroundService)provider.GetRequiredService<IHostedService>();

        await service.StartAsync(Cancel);

        // The service returns at once instead of waiting for a first tick.
        await service.ExecuteTask!.WaitAsync(TimeSpan.FromSeconds(5), Cancel);
        Assert.True(service.ExecuteTask.IsCompletedSuccessfully);
        await service.StopAsync(Cancel);
    }

    private async Task<int> CountAsync(string name)
    {
        await using var context = database.CreateContext();
        return await context.Set<WebhookDelivery>().CountAsync(row => row.Name == name, Cancel);
    }

    private async Task<WebApplication> StartAsync()
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseTestServer();
        builder.Services.AddDbContext<TestDbContext>(database.Configure);
        builder.Services.AddWebhookSignatures(options => options.Add("github", WebhookSchemes.GitHub, Secret));
        builder.Services.AddWebhookEntityFrameworkReplayGuard<TestDbContext>();
        var app = builder.Build();
        app.UseRouting();
        app.UseWebhookSignatures();
        app.MapPost("/github", () => Results.Ok()).RequireWebhookSignature("github");
        await app.StartAsync(Cancel);
        return app;
    }

    private static HttpRequestMessage Signed(string deliveryId)
    {
        var body = Encoding.UTF8.GetBytes(Body);
        var headers = WebhookSchemes.GitHub.Sign(body, WebhookSchemes.GitHub.KeyFromSecret(Secret), DateTimeOffset.UtcNow, deliveryId);
        var request = new HttpRequestMessage(HttpMethod.Post, "/github") { Content = new ByteArrayContent(body) };
        foreach (var (name, value) in headers)
        {
            request.Headers.TryAddWithoutValidation(name, value);
        }

        return request;
    }
}
