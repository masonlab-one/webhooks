using System.Globalization;

namespace MasonLab.Webhooks.Signatures.Tests;

public sealed class MailgunSchemeTests
{
    private const string SigningKey = "mailgun-test-signing-key";
    private const string Token = "a8ce0edb2dd8301dee6c2405235584e45aa91d1e9f979f3de0";
    private static readonly IWebhookSignatureScheme Scheme = WebhookSchemes.Mailgun;
    private static readonly TimeSpan Window = TimeSpan.FromMinutes(5);
    private static readonly string Seconds = Vectors.Now.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture);

    // Worked out on its own, the way Mailgun's documentation describes it: HMAC-SHA256 of timestamp + token, as hex.
    private static string Expected(string key = SigningKey, string token = Token) => Vectors.Hex(Vectors.Hmac(Vectors.Utf8(key), Seconds + token));

    private static string Json(string signature, string timestamp = "\"{0}\"", string token = Token) =>
        "{\"signature\":{\"timestamp\":" + string.Format(CultureInfo.InvariantCulture, timestamp, Seconds)
        + ",\"token\":\"" + token + "\",\"signature\":\"" + signature + "\"},\"event-data\":{\"event\":\"delivered\",\"id\":\"evt-1\"}}";

    private static IReadOnlyList<WebhookKey> Keys(params string[] keys) => [.. keys.Select(Scheme.KeyFromSecret)];

    [Fact]
    public void Verifies_a_JSON_webhook_and_names_it_by_its_token()
    {
        var result = Scheme.Verify(Vectors.Request(Json(Expected())), Keys(SigningKey), Vectors.Now, Window);

        Assert.True(result.IsValid);
        Assert.Equal(Token, result.DeliveryId);
        Assert.Equal(Vectors.Now, result.Timestamp);
    }

    [Fact]
    public void Reads_the_signature_wherever_it_sits_in_the_body()
    {
        var body = "{\"event-data\":{\"event\":\"opened\",\"signature\":\"not this one\"},\"signature\":{\"signature\":\""
            + Expected() + "\",\"token\":\"" + Token + "\",\"timestamp\":" + Seconds + "}}";

        Assert.True(Scheme.Verify(Vectors.Request(body), Keys(SigningKey), Vectors.Now, Window).IsValid);
    }

    [Fact]
    public void Verifies_a_legacy_form_webhook()
    {
        var body = $"event=delivered&recipient=someone%40example.com&timestamp={Seconds}&token={Token}&signature={Expected()}";
        var request = Vectors.Request(body, ("Content-Type", "application/x-www-form-urlencoded; charset=utf-8"));

        var result = Scheme.Verify(request, Keys(SigningKey), Vectors.Now, Window);

        Assert.True(result.IsValid);
        Assert.Equal(Token, result.DeliveryId);
    }

    [Fact]
    public void Accepts_the_previous_key_during_a_rotation()
    {
        Assert.True(Scheme.Verify(Vectors.Request(Json(Expected("old-key"))), Keys(SigningKey, "old-key"), Vectors.Now, Window).IsValid);
    }

    [Fact]
    public void Refuses_a_wrong_key()
    {
        Assert.Equal(WebhookFailure.SignatureMismatch,
            Scheme.Verify(Vectors.Request(Json(Expected("other"))), Keys(SigningKey), Vectors.Now, Window).Failure);
    }

    [Fact]
    public void Refuses_a_token_that_was_swapped()
    {
        var body = Json(Expected(), token: "b" + Token[1..]);

        Assert.Equal(WebhookFailure.SignatureMismatch, Scheme.Verify(Vectors.Request(body), Keys(SigningKey), Vectors.Now, Window).Failure);
    }

    [Fact]
    public void Refuses_an_old_webhook()
    {
        Assert.Equal(WebhookFailure.TimestampOutsideWindow,
            Scheme.Verify(Vectors.Request(Json(Expected())), Keys(SigningKey), Vectors.Now.AddMinutes(6), Window).Failure);
    }

    [Theory]
    [InlineData("""{"event-data":{}}""", WebhookFailure.MissingSignature)]
    [InlineData("not json", WebhookFailure.MissingSignature)]
    [InlineData("""{"signature":"flat"}""", WebhookFailure.MissingSignature)]
    [InlineData("""{"signature":{"timestamp":"1766656800","signature":"00"}}""", WebhookFailure.MissingId)]
    [InlineData("""{"signature":{"token":"t","signature":"00"}}""", WebhookFailure.MissingTimestamp)]
    [InlineData("""{"signature":{"timestamp":"1766656800","token":"t","signature":"zz"}}""", WebhookFailure.MalformedSignature)]
    public void Reports_what_is_missing(string body, WebhookFailure failure)
    {
        Assert.Equal(failure, Scheme.Verify(Vectors.Request(body), Keys(SigningKey), Vectors.Now, Window).Failure);
    }

    [Fact]
    public void Needs_a_key()
    {
        Assert.Equal(WebhookFailure.NoKeys, Scheme.Verify(Vectors.Request(Json(Expected())), [], Vectors.Now, Window).Failure);
    }

    [Fact]
    public void Builds_the_signature_for_test_bodies()
    {
        Assert.Equal(Expected(), WebhookSchemes.MailgunSignature(Scheme.KeyFromSecret(SigningKey), Seconds, Token));
    }

    [Fact]
    public void Has_no_headers_to_sign()
    {
        Assert.Throws<NotSupportedException>(() => Scheme.Sign(Vectors.Utf8("{}"), Scheme.KeyFromSecret(SigningKey), Vectors.Now));
    }
}
