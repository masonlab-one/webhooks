namespace MasonLab.Webhooks.Signatures.Tests;

public sealed class StandardWebhooksSchemeTests
{
    // The test vector published with the Standard Webhooks libraries.
    private const string Secret = "whsec_MfKQ9r8GKYqrTwjUPD8ILPZIo2LaLaSw";
    private const string Id = "msg_p5jXN8AQM9LWM0D4loKWxJek";
    private const string Body = """{"test": 2432232314}""";
    private const string Signature = "v1,g0hM9SsE+OTPJTGt/tmIKtSyZlE3uFJELVlNIOLJ1OE=";
    private static readonly DateTimeOffset SignedAt = DateTimeOffset.FromUnixTimeSeconds(1_614_265_330);
    private static readonly IWebhookSignatureScheme Scheme = WebhookSchemes.StandardWebhooks;

    private static WebhookRequest Delivery(string signature = Signature, string id = Id, string timestamp = "1614265330") =>
        Vectors.Request(Body, ("webhook-id", id), ("webhook-timestamp", timestamp), ("webhook-signature", signature));

    [Fact]
    public void Verifies_the_published_vector()
    {
        var result = Scheme.Verify(Delivery(), [Scheme.KeyFromSecret(Secret)], SignedAt, TimeSpan.FromMinutes(5));

        Assert.True(result.IsValid);
        Assert.Equal(Id, result.DeliveryId);
        Assert.Equal(SignedAt, result.Timestamp);
    }

    [Fact]
    public void Signs_the_published_vector()
    {
        var headers = Scheme.Sign(Vectors.Utf8(Body), Scheme.KeyFromSecret(Secret), SignedAt, Id);

        Assert.Equal(Signature, headers["webhook-signature"]);
        Assert.Equal("1614265330", headers["webhook-timestamp"]);
        Assert.Equal(Id, headers["Webhook-Id"]);
    }

    [Fact]
    public void Accepts_any_entry_of_a_rotating_sender()
    {
        var result = Scheme.Verify(Delivery("v1,AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA= v1a,ignored " + Signature),
            [Scheme.KeyFromSecret(Secret)], SignedAt, TimeSpan.FromMinutes(5));

        Assert.True(result.IsValid);
    }

    [Fact]
    public void Accepts_the_previous_key_during_a_rotation()
    {
        var current = WebhookKey.FromBase64("whsec_" + Convert.ToBase64String(new byte[24]), "whsec_");
        var result = Scheme.Verify(Delivery(), [current, Scheme.KeyFromSecret(Secret)], SignedAt, TimeSpan.FromMinutes(5));

        Assert.True(result.IsValid);
    }

    [Fact]
    public void Accepts_a_raw_text_key_for_older_secrets()
    {
        var key = WebhookKey.FromText("plain-old-secret");
        var headers = Scheme.Sign(Vectors.Utf8(Body), key, SignedAt, Id);
        var request = Vectors.Request(Body, [.. headers.Select(pair => (pair.Key, pair.Value))]);

        Assert.True(Scheme.Verify(request, [key], SignedAt, TimeSpan.FromMinutes(5)).IsValid);
    }

    [Theory]
    [InlineData(-301, false)]
    [InlineData(-300, true)]
    [InlineData(300, true)]
    [InlineData(301, false)]
    public void Checks_the_timestamp_window_both_ways(int offsetSeconds, bool valid)
    {
        var result = Scheme.Verify(Delivery(), [Scheme.KeyFromSecret(Secret)], SignedAt.AddSeconds(-offsetSeconds), TimeSpan.FromMinutes(5));

        Assert.Equal(valid, result.IsValid);
        if (!valid)
        {
            Assert.Equal(WebhookFailure.TimestampOutsideWindow, result.Failure);
        }
    }

    [Fact]
    public void Refuses_a_changed_body()
    {
        var request = Vectors.Request(Body + " ", ("webhook-id", Id), ("webhook-timestamp", "1614265330"), ("webhook-signature", Signature));

        Assert.Equal(WebhookFailure.SignatureMismatch, Scheme.Verify(request, [Scheme.KeyFromSecret(Secret)], SignedAt, TimeSpan.FromMinutes(5)).Failure);
    }

    [Fact]
    public void Refuses_a_changed_id()
    {
        Assert.Equal(WebhookFailure.SignatureMismatch,
            Scheme.Verify(Delivery(id: "msg_other"), [Scheme.KeyFromSecret(Secret)], SignedAt, TimeSpan.FromMinutes(5)).Failure);
    }

    [Theory]
    [InlineData("v2,g0hM9SsE+OTPJTGt/tmIKtSyZlE3uFJELVlNIOLJ1OE=")]
    [InlineData("v1,not base64!")]
    [InlineData("v1,AAAA")]
    public void Reports_unreadable_signatures(string signature)
    {
        Assert.Equal(WebhookFailure.MalformedSignature,
            Scheme.Verify(Delivery(signature), [Scheme.KeyFromSecret(Secret)], SignedAt, TimeSpan.FromMinutes(5)).Failure);
    }

    [Fact]
    public void Reports_what_is_missing()
    {
        var key = Scheme.KeyFromSecret(Secret);
        var window = TimeSpan.FromMinutes(5);
        Assert.Equal(WebhookFailure.MissingSignature, Scheme.Verify(Vectors.Request(Body, ("webhook-id", Id)), [key], SignedAt, window).Failure);
        Assert.Equal(WebhookFailure.MissingId,
            Scheme.Verify(Vectors.Request(Body, ("webhook-signature", Signature)), [key], SignedAt, window).Failure);
        Assert.Equal(WebhookFailure.MissingTimestamp, Scheme.Verify(Delivery(timestamp: "-5"), [key], SignedAt, window).Failure);
        Assert.Equal(WebhookFailure.NoKeys, Scheme.Verify(Delivery(), [], SignedAt, window).Failure);
    }

    [Fact]
    public void Needs_a_delivery_id_to_sign()
    {
        Assert.Throws<ArgumentNullException>(() => Scheme.Sign(Vectors.Utf8(Body), Scheme.KeyFromSecret(Secret), SignedAt));
    }
}
