using System.Net;
using MasonLab.Webhooks.Signatures.AspNetCore;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace MasonLab.Webhooks.Signatures.Tests;

public sealed class AspNetCoreTests
{
    private const string Body = """{"id":"pay_1"}""";

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Minimal_api_gets_the_verified_delivery_and_the_untouched_body()
    {
        await using var app = await TestApp.StartAsync();

        var response = await app.Client.SendAsync(TestApp.Signed("/minimal/polar", "polar", Body), Cancel);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("\"deliveryId\":\"msg_1\"", await response.Content.ReadAsStringAsync(Cancel), StringComparison.Ordinal);
        Assert.Equal(Body, app.LastBody);
    }

    [Fact]
    public async Task Controller_action_with_the_attribute_is_guarded()
    {
        await using var app = await TestApp.StartAsync();

        var good = await app.Client.SendAsync(TestApp.Signed("/mvc/payments", "stripe", Body), Cancel);
        var bad = await app.Client.SendAsync(TestApp.Message("/mvc/payments", Body, [KeyValuePair.Create("Stripe-Signature", "t=1,v1=00")]), Cancel);

        Assert.Equal(HttpStatusCode.OK, good.StatusCode);
        Assert.Equal("pay_1:True", await good.Content.ReadAsStringAsync(Cancel));
        Assert.Equal(HttpStatusCode.Unauthorized, bad.StatusCode);
    }

    [Fact]
    public async Task Refuses_a_bad_signature_with_problem_details_before_the_handler_runs()
    {
        await using var app = await TestApp.StartAsync();
        var request = TestApp.Signed("/minimal/polar", "polar", Body);
        request.Content = new StringContent("""{"id":"pay_2"}""", System.Text.Encoding.UTF8, "application/json");

        var response = await app.Client.SendAsync(request, Cancel);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal(0, app.Calls);
    }

    [Fact]
    public async Task Accepts_the_previous_secret_during_a_rotation()
    {
        await using var app = await TestApp.StartAsync();
        var old = WebhookKey.FromText("old-key");
        var headers = WebhookSchemes.StandardWebhooks.Sign(Vectors.Utf8(Body), old, Vectors.Now, "msg_old");

        var response = await app.Client.SendAsync(TestApp.Message("/minimal/polar", Body, headers), Cancel);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Refuses_a_replayed_delivery()
    {
        await using var app = await TestApp.StartAsync();

        var first = await app.Client.SendAsync(TestApp.Signed("/minimal/polar", "polar", Body), Cancel);
        var second = await app.Client.SendAsync(TestApp.Signed("/minimal/polar", "polar", Body), Cancel);

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, second.StatusCode);
        Assert.Equal(1, app.Calls);
    }

    [Fact]
    public async Task Lets_the_provider_retry_after_the_handler_fails()
    {
        await using var app = await TestApp.StartAsync(failFirst: 1);

        var first = await app.Client.SendAsync(TestApp.Signed("/minimal/polar", "polar", Body), Cancel);
        var retry = await app.Client.SendAsync(TestApp.Signed("/minimal/polar", "polar", Body), Cancel);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, first.StatusCode);
        Assert.Equal(HttpStatusCode.OK, retry.StatusCode);
    }

    [Fact]
    public async Task Allows_replays_when_turned_off()
    {
        await using var app = await TestApp.StartAsync(configure: options => options.RejectReplays = false);

        await app.Client.SendAsync(TestApp.Signed("/minimal/polar", "polar", Body), Cancel);
        var second = await app.Client.SendAsync(TestApp.Signed("/minimal/polar", "polar", Body), Cancel);

        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
    }

    [Fact]
    public async Task Refuses_a_stale_delivery()
    {
        await using var app = await TestApp.StartAsync();

        var response = await app.Client.SendAsync(TestApp.Signed("/minimal/polar", "polar", Body, at: Vectors.Now.AddMinutes(-6)), Cancel);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Refuses_a_body_over_the_limit_with_413()
    {
        await using var app = await TestApp.StartAsync(configure: options => options.MaxBodyBytes = 10);

        var response = await app.Client.SendAsync(TestApp.Signed("/minimal/polar", "polar", Body), Cancel);

        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, response.StatusCode);
        Assert.Equal(0, app.Calls);
    }

    [Fact]
    public async Task Leaves_other_endpoints_alone()
    {
        await using var app = await TestApp.StartAsync();

        var response = await app.Client.SendAsync(TestApp.Message("/minimal/open", "{}", []), Cancel);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Never_runs_a_guarded_handler_when_the_middleware_is_missing()
    {
        await using var app = await TestApp.StartAsync(useMiddleware: false);

        var minimal = await Assert.ThrowsAsync<InvalidOperationException>(
            () => app.Client.SendAsync(TestApp.Signed("/minimal/polar", "polar", Body), Cancel));
        var mvc = await Assert.ThrowsAsync<InvalidOperationException>(
            () => app.Client.SendAsync(TestApp.Signed("/mvc/payments", "stripe", Body), Cancel));

        Assert.Contains("UseWebhookSignatures", minimal.Message, StringComparison.Ordinal);
        Assert.Contains("'stripe'", mvc.Message, StringComparison.Ordinal);
        Assert.Equal(0, app.Calls);
    }

    [Fact]
    public async Task Reads_keys_from_a_custom_source()
    {
        await using var app = await TestApp.StartAsync(
            configure: options => options.AddWithKeySource("polar", WebhookSchemes.StandardWebhooks),
            services: services => services.AddSingleton<IWebhookKeySource>(new TenantKeys()));
        var key = WebhookKey.FromText("tenant-a");
        var headers = WebhookSchemes.StandardWebhooks.Sign(Vectors.Utf8(Body), key, Vectors.Now, "msg_t");
        var request = TestApp.Message("/minimal/polar", Body, headers);
        request.Headers.Add("X-Tenant", "a");

        var response = await app.Client.SendAsync(request, Cancel);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    private sealed class TenantKeys : IWebhookKeySource
    {
        public ValueTask<IReadOnlyList<WebhookKey>> GetKeysAsync(
            string name, IWebhookSignatureScheme scheme, HttpContext context, CancellationToken cancellationToken) =>
            ValueTask.FromResult<IReadOnlyList<WebhookKey>>(
                context.Request.Headers["X-Tenant"] == "a" ? [WebhookKey.FromText("tenant-a")] : []);
    }
}
