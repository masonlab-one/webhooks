using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using MasonLab.Webhooks.Signatures.AspNetCore;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace MasonLab.Webhooks.Signatures.Tests;

public sealed class MailgunAspNetCoreTests
{
    private const string SigningKey = "mailgun-test-signing-key";

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Accepts_a_signed_webhook_once_and_still_binds_the_body()
    {
        await using var app = await StartAsync();
        var client = app.GetTestClient();
        var token = Guid.NewGuid().ToString("N");

        var first = await client.PostAsync("/mailgun", Signed(token), Cancel);
        var replay = await client.PostAsync("/mailgun", Signed(token), Cancel);

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal($"delivered:{token}", await first.Content.ReadFromJsonAsync<string>(Cancel));
        Assert.Equal(HttpStatusCode.Unauthorized, replay.StatusCode);
    }

    [Fact]
    public async Task Refuses_an_unsigned_webhook()
    {
        await using var app = await StartAsync();

        var response = await app.GetTestClient().PostAsync("/mailgun",
            new StringContent("""{"event-data":{"event":"delivered"}}""", Encoding.UTF8, "application/json"), Cancel);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    private static async Task<WebApplication> StartAsync()
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseTestServer();
        builder.Services.AddSingleton<TimeProvider>(new FixedTimeProvider(Vectors.Now));
        builder.Services.AddWebhookSignatures(options => options.Add("mailgun", WebhookSchemes.Mailgun, SigningKey));
        var app = builder.Build();
        app.UseRouting();
        app.UseWebhookSignatures();
        app.MapPost("/mailgun", (MailgunWebhook webhook, HttpContext context) =>
            Results.Ok($"{webhook.EventData.Event}:{context.GetWebhookVerification()!.DeliveryId}")).RequireWebhookSignature("mailgun");
        await app.StartAsync(Cancel);
        return app;
    }

    private static StringContent Signed(string token)
    {
        var seconds = Vectors.Now.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture);
        var signature = WebhookSchemes.MailgunSignature(WebhookSchemes.Mailgun.KeyFromSecret(SigningKey), seconds, token);
        var body = "{\"signature\":{\"timestamp\":\"" + seconds + "\",\"token\":\"" + token + "\",\"signature\":\"" + signature
            + "\"},\"event-data\":{\"event\":\"delivered\"}}";
        return new StringContent(body, Encoding.UTF8, "application/json");
    }
}
