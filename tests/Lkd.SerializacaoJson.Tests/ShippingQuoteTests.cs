using System.Net;
using System.Text.Json;
using Lkd.SerializacaoJson.Tests.Infrastructure;
using static Lkd.SerializacaoJson.Tests.Infrastructure.ProblemAssertions;

namespace Lkd.SerializacaoJson.Tests;

/// <summary>Peça 2: polimorfismo com discriminador <c>type</c> (em qualquer posição).</summary>
public sealed class ShippingQuoteTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private const string Url = "/api/json/shipping/quote";

    private async Task<(HttpResponseMessage Response, string Raw)> Quote(string json)
    {
        var response = await factory.CreateClient().PostAsync(Url, TestJson.Body(json));
        return (response, await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Express_quote()
    {
        var (response, raw) = await Quote("""{"type":"express","days":1,"fee":29.90}""");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(
            """{"option":{"type":"express","days":1,"fee":29.90},"summary":"express: 1 dia(s), frete 29.90"}""",
            raw);
    }

    [Fact]
    public async Task Discriminator_out_of_order_is_accepted_and_written_first()
    {
        var (response, raw) = await Quote("""{"days":2,"fee":19.9,"type":"express"}""");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.StartsWith("{\"option\":{\"type\":\"express\"", raw);
        using var json = JsonDocument.Parse(raw);
        Assert.Equal("express: 2 dia(s), frete 19.90", json.RootElement.GetProperty("summary").GetString());
    }

    [Fact]
    public async Task Pickup_quote()
    {
        var (response, raw) = await Quote("""{"storeCode":"SP-01","type":"pickup"}""");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("""{"option":{"type":"pickup","storeCode":"SP-01"},"summary":"pickup: loja SP-01"}""", raw);
    }

    [Theory]
    [InlineData("""{"type":"drone","days":1}""")]   // discriminador desconhecido -> JsonException no ModelState
    [InlineData("""{"days":1,"fee":9.90}""")]       // sem discriminador -> NotSupportedException (base abstrata)
    public async Task Unknown_or_missing_type_is_400_unknown_type_not_500(string body)
    {
        var response = await factory.CreateClient().PostAsync(Url, TestJson.Body(body));

        var root = await AssertProblem(response, HttpStatusCode.BadRequest);
        Assert.Equal("Invalid JSON", root.GetProperty("title").GetString());
        Assert.Equal("The request body is not valid JSON for this endpoint.", root.GetProperty("detail").GetString());
        Assert.Equal("https://tools.ietf.org/html/rfc9110#section-15.5.1", root.GetProperty("type").GetString());
        Assert.Equal("unknown-type", root.GetProperty("reason").GetString());
        Assert.Equal(Url, root.GetProperty("instance").GetString());
    }

    [Fact]
    public async Task Unknown_property_in_a_subtype_is_400_unknown_property()
    {
        var response = await factory.CreateClient().PostAsync(Url, TestJson.Body("""{"type":"pickup","storeCode":"SP-01","drone":true}"""));

        var root = await AssertProblem(response, HttpStatusCode.BadRequest);
        Assert.Equal("unknown-property", root.GetProperty("reason").GetString());
        Assert.Equal("drone", root.GetProperty("property").GetString());
    }
}
