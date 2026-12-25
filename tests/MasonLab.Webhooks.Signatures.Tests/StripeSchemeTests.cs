namespace MasonLab.Webhooks.Signatures.Tests;

public sealed class StripeSchemeTests
{
    private const string Secret = "whsec_test_stripe_secret";
    private const string Body = """{"id":"evt_1","type":"invoice.paid"}""";
    private static readonly IWebhookSignatureScheme Scheme = WebhookSchemes.Stripe;
    private static readonly TimeSpan Window = TimeSpan.FromMinutes(5);
    private static readonly string Seconds = Vectors.Now.ToUnixTimeSeconds().ToString(System.Globalization.CultureInfo.InvariantCulture);

    private static string Expected(string secret = Secret) => Vectors.Hex(Vectors.Hmac(Vectors.Utf8(secret), $"{Seconds}.{Body}"));

    [Fact]
    public void Verifies_a_delivery_signed_as_Stripe_documents()
    {
        var request = Vectors.Request(Body, ("Stripe-Signature", $"t={Seconds},v1={Expected()},v0=legacy"));

        var result = Scheme.Verify(request, [Scheme.KeyFromSecret(Secret)], Vectors.Now, Window);

        Assert.True(result.IsValid);
        Assert.Equal(Expected(), result.DeliveryId);
        Assert.Equal(Vectors.Now, result.Timestamp);
    }

    [Fact]
    public void Uses_the_secret_as_written_including_its_prefix()
    {
        Assert.Equal(Vectors.Utf8(Secret), Scheme.KeyFromSecret(Secret).Bytes.ToArray());
    }

    [Fact]
    public void Signs_like_Stripe()
    {
        var headers = Scheme.Sign(Vectors.Utf8(Body), Scheme.KeyFromSecret(Secret), Vectors.Now);

        Assert.Equal($"t={Seconds},v1={Expected()}", headers["Stripe-Signature"]);
    }

    [Fact]
    public void Accepts_any_v1_entry_while_Stripe_rolls_a_secret()
    {
        var request = Vectors.Request(Body, ("Stripe-Signature", $"t={Seconds},v1={Expected("old")},v1={Expected()}"));

        Assert.True(Scheme.Verify(request, [Scheme.KeyFromSecret(Secret)], Vectors.Now, Window).IsValid);
    }

    [Fact]
    public void Refuses_an_old_delivery()
    {
        var request = Vectors.Request(Body, ("Stripe-Signature", $"t={Seconds},v1={Expected()}"));

        Assert.Equal(WebhookFailure.TimestampOutsideWindow,
            Scheme.Verify(request, [Scheme.KeyFromSecret(Secret)], Vectors.Now.AddMinutes(6), Window).Failure);
    }

    [Theory]
    [InlineData("v1=abc", WebhookFailure.MissingTimestamp)]
    [InlineData("t=1766656800", WebhookFailure.MalformedSignature)]
    [InlineData("t=1766656800,v1=zz", WebhookFailure.MalformedSignature)]
    public void Reports_unreadable_headers(string header, WebhookFailure failure)
    {
        Assert.Equal(failure, Scheme.Verify(Vectors.Request(Body, ("Stripe-Signature", header)), [Scheme.KeyFromSecret(Secret)], Vectors.Now, Window).Failure);
    }

    [Fact]
    public void Refuses_another_secret()
    {
        var request = Vectors.Request(Body, ("Stripe-Signature", $"t={Seconds},v1={Expected("other")}"));

        Assert.Equal(WebhookFailure.SignatureMismatch, Scheme.Verify(request, [Scheme.KeyFromSecret(Secret)], Vectors.Now, Window).Failure);
    }
}
