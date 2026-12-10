using System.Net;
using System.Text.Json.Nodes;
using Lkd.SerializacaoJson.Tests.Infrastructure;

namespace Lkd.SerializacaoJson.Tests;

/// <summary>Peça 1: o showcase é o MESMO JSON do contrato (e do repo Java).</summary>
public sealed class ShowcaseTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    // Copiado do smoke.sh (idêntico nos dois repos).
    private const string Expected =
        """{"id":"665f1c2e8a1b2c3d4e5f6a7b","name":"Teclado mecânico","sku":"KB-001","price":199.90,"availability":"LOW_STOCK","createdAt":"2026-12-11T12:00:00.123Z","releaseDate":"2026-12-11","tags":["periférico","usb-c"],"dimensions":{"widthCm":44.5,"heightCm":3.8,"depthCm":13.2},"attributes":{"layout":"ABNT2","switch":"brown"},"shipping":[{"type":"express","days":1,"fee":29.90},{"type":"pickup","storeCode":"SP-01"}],"supplier":{"name":"ACME Periféricos Ltda","country":"BR"}}""";

    [Fact]
    public async Task Showcase_matches_the_contract()
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-Correlation-Id", "test-123");

        var response = await client.GetAsync("/api/json/showcase");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal("test-123", Assert.Single(response.Headers.GetValues("X-Correlation-Id")));

        var raw = await response.Content.ReadAsStringAsync();
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(Expected), JsonNode.Parse(raw)), raw);
    }

    [Fact]
    public async Task Showcase_raw_text_has_the_details_the_post_talks_about()
    {
        var raw = await factory.CreateClient().GetStringAsync("/api/json/showcase");

        Assert.Contains("\"name\":\"Teclado mecânico\"", raw);          // acento sem escape
        Assert.Contains("\"availability\":\"LOW_STOCK\"", raw);         // enum como string UPPER_SNAKE
        Assert.DoesNotContain("discountPrice", raw);                    // null omitido
        Assert.DoesNotContain("legalName", raw);                        // mix-in: renomeado
        Assert.DoesNotContain("internalCode", raw);                     // mix-in: ignorado
        Assert.Contains("{\"type\":\"express\"", raw);                  // discriminador primeiro
        Assert.Contains("\"price\":199.90", raw);                       // escala do decimal
        Assert.Contains("\"fee\":29.90", raw);
        Assert.Contains("\"createdAt\":\"2026-12-11T12:00:00.123Z\"", raw);
        Assert.Contains("\"releaseDate\":\"2026-12-11\"", raw);
        Assert.DoesNotContain("\n", raw);                               // compacto (sem indentação)
    }
}
