namespace MasonLab.Webhooks.Signatures.Tests;

public sealed class KeyAndRequestTests
{
    [Fact]
    public void Never_prints_the_key()
    {
        Assert.Equal("WebhookKey(****)", WebhookKey.FromText("very secret").ToString());
    }

    [Fact]
    public void Drops_the_prefix_only_when_present()
    {
        var encoded = Convert.ToBase64String([1, 2, 3]);

        Assert.Equal([1, 2, 3], WebhookKey.FromBase64("whsec_" + encoded, "whsec_").Bytes.ToArray());
        Assert.Equal([1, 2, 3], WebhookKey.FromBase64(encoded, "whsec_").Bytes.ToArray());
    }

    [Fact]
    public void Try_from_base64_reports_text_that_is_not_base64()
    {
        Assert.False(WebhookKey.TryFromBase64("whsec_not base64!", "whsec_", out var none));
        Assert.Null(none);
        Assert.False(WebhookKey.TryFromBase64("", null, out _));
        Assert.True(WebhookKey.TryFromBase64("whsec_" + Convert.ToBase64String([9]), "whsec_", out var key));
        Assert.Equal([9], key.Bytes.ToArray());
    }

    [Fact]
    public void Refuses_empty_keys()
    {
        Assert.Throws<FormatException>(() => WebhookKey.FromBase64("whsec_", "whsec_"));
        Assert.Throws<ArgumentException>(() => WebhookKey.FromBytes([]));
        Assert.ThrowsAny<ArgumentException>(() => WebhookKey.FromText(""));
    }

    [Fact]
    public void Copies_the_bytes_it_is_given()
    {
        byte[] bytes = [1, 2];
        var key = WebhookKey.FromBytes(bytes);
        bytes[0] = 9;

        Assert.Equal([1, 2], key.Bytes.ToArray());
    }

    [Fact]
    public void Reads_headers_in_any_case_and_joins_repeats()
    {
        var request = Vectors.Request("", ("X-One", " a "), ("x-one", "b"), ("X-Blank", "  "));

        Assert.Equal("a ,b", request.Header("X-ONE"));
        Assert.Null(request.Header("X-Blank"));
        Assert.Null(request.Header("X-Missing"));
    }
}
