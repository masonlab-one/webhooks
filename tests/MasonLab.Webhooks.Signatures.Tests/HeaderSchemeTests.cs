namespace MasonLab.Webhooks.Signatures.Tests;

public sealed class HeaderSchemeTests
{
    private static readonly TimeSpan Window = TimeSpan.FromMinutes(5);

    [Fact]
    public void Verifies_the_GitHub_documentation_example()
    {
        // From GitHub's "Validating webhook deliveries" page.
        var request = Vectors.Request("Hello, World!",
            ("X-Hub-Signature-256", "sha256=757107ea0eb2509fc211221cce984b8a37570b6d7586c22c46f4379c8b043e17"),
            ("X-GitHub-Delivery", "72d3162e-cc78-11e3-81ab-4c9367dc0958"));
        var scheme = WebhookSchemes.GitHub;

        var result = scheme.Verify(request, [scheme.KeyFromSecret("It's a Secret to Everybody")], Vectors.Now, Window);

        Assert.True(result.IsValid);
        Assert.Equal("72d3162e-cc78-11e3-81ab-4c9367dc0958", result.DeliveryId);
        Assert.Null(result.Timestamp);
    }

    [Fact]
    public void Verifies_the_Slack_documentation_example()
    {
        // From Slack's "Verifying requests from Slack" page.
        const string body = "token=xyzz0WbapA4vBCDEFasx0q6G&team_id=T1DC2JH3J&team_domain=testteamnow&channel_id=G8PSS9T3V"
            + "&channel_name=foobar&user_id=U2CERLKJA&user_name=roadrunner&command=%2Fwebhook-collect&text="
            + "&response_url=https%3A%2F%2Fhooks.slack.com%2Fcommands%2FT1DC2JH3J%2F397700885554%2F96rGlfmibIGlgcZRskXaIFfN"
            + "&trigger_id=398738663015.47445629121.803a0bc887a14d10d2c447fce8b6703c";
        var request = Vectors.Request(body,
            ("X-Slack-Request-Timestamp", "1531420618"),
            ("X-Slack-Signature", "v0=a2114d57b48eac39b9ad189dd8316235a7b4a8d21a10bd27519666489c69b503"));
        var scheme = WebhookSchemes.Slack;

        var result = scheme.Verify(request, [scheme.KeyFromSecret("8f742231b10e8888abcd99yyyzzz85a5")],
            DateTimeOffset.FromUnixTimeSeconds(1_531_420_618), Window);

        Assert.True(result.IsValid);
    }

    [Fact]
    public void Verifies_Shopify_base64_signatures()
    {
        var scheme = WebhookSchemes.Shopify;
        var signature = Convert.ToBase64String(Vectors.Hmac(Vectors.Utf8("shopify-secret"), """{"id":1}"""));
        var request = Vectors.Request("""{"id":1}""", ("X-Shopify-Hmac-Sha256", signature), ("X-Shopify-Webhook-Id", "b54557e4"));

        var result = scheme.Verify(request, [scheme.KeyFromSecret("shopify-secret")], Vectors.Now, Window);

        Assert.True(result.IsValid);
        Assert.Equal("b54557e4", result.DeliveryId);
    }

    [Fact]
    public void Uses_the_signature_as_delivery_id_when_the_provider_sends_none()
    {
        var scheme = WebhookSchemes.Hmac(new HmacSchemeOptions { SignatureHeader = "X-Signature" });
        var signature = Vectors.Hex(Vectors.Hmac(Vectors.Utf8("k"), "body"));

        var result = scheme.Verify(Vectors.Request("body", ("x-signature", signature.ToUpperInvariant())), [WebhookKey.FromText("k")], Vectors.Now, Window);

        Assert.True(result.IsValid);
        Assert.Equal(signature, result.DeliveryId);
    }

    [Fact]
    public void Signs_id_and_timestamp_when_asked()
    {
        var scheme = WebhookSchemes.Hmac(new HmacSchemeOptions
        {
            SignatureHeader = "X-Signature",
            SignaturePrefix = "sha256=",
            IdHeader = "X-Delivery",
            SignsId = true,
            TimestampHeader = "X-Timestamp",
            Separator = ":",
            SecretIsBase64 = true,
            SecretPrefix = "key_",
        });
        var key = scheme.KeyFromSecret("key_" + Convert.ToBase64String(Vectors.Utf8("raw key")));
        var seconds = Vectors.Now.ToUnixTimeSeconds();

        var headers = scheme.Sign(Vectors.Utf8("{}"), key, Vectors.Now, "d-1");

        Assert.Equal("sha256=" + Vectors.Hex(Vectors.Hmac(Vectors.Utf8("raw key"), $"d-1:{seconds}:{{}}")), headers["X-Signature"]);
        Assert.Equal("d-1", headers["X-Delivery"]);
        var request = Vectors.Request("{}", [.. headers.Select(pair => (pair.Key, pair.Value))]);
        Assert.True(scheme.Verify(request, [key], Vectors.Now, Window).IsValid);
        Assert.Equal(WebhookFailure.TimestampOutsideWindow, scheme.Verify(request, [key], Vectors.Now.AddHours(1), Window).Failure);
        var noId = Vectors.Request("{}", ("X-Signature", headers["X-Signature"]), ("X-Timestamp", headers["X-Timestamp"]));
        Assert.Equal(WebhookFailure.MissingId, scheme.Verify(noId, [key], Vectors.Now, Window).Failure);
    }

    [Fact]
    public void Refuses_a_missing_prefix()
    {
        var scheme = WebhookSchemes.GitHub;
        var request = Vectors.Request("x", ("X-Hub-Signature-256", Vectors.Hex(Vectors.Hmac(Vectors.Utf8("k"), "x"))));

        Assert.Equal(WebhookFailure.MalformedSignature, scheme.Verify(request, [WebhookKey.FromText("k")], Vectors.Now, Window).Failure);
    }

    [Fact]
    public void Rejects_options_that_cannot_work()
    {
        Assert.Throws<ArgumentException>(() => WebhookSchemes.Hmac(new HmacSchemeOptions { SignatureHeader = " " }));
        Assert.Throws<ArgumentException>(() => WebhookSchemes.Hmac(new HmacSchemeOptions { SignatureHeader = "X-S", SignsId = true }));
    }
}
