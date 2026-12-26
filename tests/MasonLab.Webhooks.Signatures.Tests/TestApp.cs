using System.Net.Http.Headers;
using MasonLab.Webhooks.Signatures.AspNetCore;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace MasonLab.Webhooks.Signatures.Tests;

// A small app with one minimal API endpoint and one controller action, both guarded.
internal sealed class TestApp : IAsyncDisposable
{
    public const string StripeSecret = "whsec_stripe_test";
    public const string PolarSecret = "whsec_" + "cG9sYXItdGVzdC1zZWNyZXQta2V5";

    private readonly WebApplication _app;

    private TestApp(WebApplication app) => _app = app;

    public HttpClient Client { get; private set; } = null!;

    public int Calls { get; private set; }

    public string? LastBody { get; private set; }

    public static async Task<TestApp> StartAsync(
        bool useMiddleware = true,
        Action<WebhookSignaturesOptions>? configure = null,
        Action<IServiceCollection>? services = null,
        int failFirst = 0)
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseTestServer();
        builder.Services.AddSingleton<TimeProvider>(new FixedTimeProvider(Vectors.Now));
        builder.Services.AddControllers().AddApplicationPart(typeof(TestApp).Assembly);
        builder.Services.AddProblemDetails();
        builder.Services.AddWebhookSignatures(options =>
        {
            options.Add("stripe", WebhookSchemes.Stripe, StripeSecret)
                .Add("polar", WebhookSchemes.StandardWebhooks, PolarSecret, "whsec_" + Convert.ToBase64String(Vectors.Utf8("old-key")));
            configure?.Invoke(options);
        });
        services?.Invoke(builder.Services);
        var app = builder.Build();
        TestApp? test = null;
        app.UseRouting();
        if (useMiddleware)
        {
            app.UseWebhookSignatures();
        }

        app.MapPost("/minimal/polar", async (HttpContext context, PaymentEvent payment) =>
        {
            test!.Calls++;
            // Binding has read the body; it stays buffered, so rewind to read the raw bytes again.
            context.Request.Body.Position = 0;
            using var reader = new StreamReader(context.Request.Body);
            test.LastBody = await reader.ReadToEndAsync(context.RequestAborted);
            return test.Calls <= failFirst
                ? Results.StatusCode(StatusCodes.Status503ServiceUnavailable)
                : Results.Ok(new { payment.Id, context.GetWebhookVerification()!.DeliveryId });
        }).RequireWebhookSignature("polar");
        app.MapPost("/minimal/open", () => Results.Ok());
        app.MapControllers();
        test = new TestApp(app);
        await app.StartAsync(TestContext.Current.CancellationToken);
        test.Client = app.GetTestClient();
        return test;
    }

    public static HttpRequestMessage Signed(string path, string name, string body, string? deliveryId = "msg_1", DateTimeOffset? at = null)
    {
        var scheme = name == "stripe" ? WebhookSchemes.Stripe : WebhookSchemes.StandardWebhooks;
        var key = scheme.KeyFromSecret(name == "stripe" ? StripeSecret : PolarSecret);
        return Message(path, body, scheme.Sign(Vectors.Utf8(body), key, at ?? Vectors.Now, deliveryId));
    }

    public static HttpRequestMessage Message(string path, string body, IEnumerable<KeyValuePair<string, string>> headers)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, path)
        {
            Content = new StringContent(body),
        };
        request.Content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
        foreach (var (name, value) in headers)
        {
            request.Headers.TryAddWithoutValidation(name, value);
        }

        return request;
    }

    public async ValueTask DisposeAsync()
    {
        Client.Dispose();
        await _app.DisposeAsync();
    }
}
