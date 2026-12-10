using System.Net;
using System.Text.Json;
using Lkd.SerializacaoJson.Tests.Infrastructure;
using static Lkd.SerializacaoJson.Tests.Infrastructure.ProblemAssertions;

namespace Lkd.SerializacaoJson.Tests;

/// <summary>Peça 3: entrada estrita (desconhecida, duplicada, quebrada) -> 400 "Invalid JSON" com <c>reason</c>.</summary>
public sealed class StrictInputTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private HttpClient Client()
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-Api-Key", ApiFactory.ApiKey);
        return client;
    }

    private static async Task<JsonElement> AssertInvalidJson(HttpResponseMessage response, string reason, string instance)
    {
        var root = await AssertProblem(response, HttpStatusCode.BadRequest);
        Assert.Equal("https://tools.ietf.org/html/rfc9110#section-15.5.1", root.GetProperty("type").GetString());
        Assert.Equal("Invalid JSON", root.GetProperty("title").GetString());
        Assert.Equal("The request body is not valid JSON for this endpoint.", root.GetProperty("detail").GetString());
        Assert.Equal(instance, root.GetProperty("instance").GetString());
        Assert.Equal(reason, root.GetProperty("reason").GetString());
        Assert.False(root.TryGetProperty("errors", out _), root.ToString());
        return root;
    }

    [Fact]
    public async Task Unknown_property_is_400_unknown_property()
    {
        var response = await Client().PostAsync("/api/products",
            TestJson.Body("""{"name":"Teclado","sku":"KB-001","price":199.90,"stock":10,"color":"preto"}"""));

        var root = await AssertInvalidJson(response, "unknown-property", "/api/products");
        Assert.Equal("color", root.GetProperty("property").GetString());
    }

    [Fact]
    public async Task Duplicate_property_is_400_duplicate_property()
    {
        var response = await Client().PostAsync("/api/products",
            TestJson.Body("""{"name":"Teclado","name":"Mouse","sku":"KB-001","price":199.90,"stock":10}"""));

        var root = await AssertInvalidJson(response, "duplicate-property", "/api/products");
        // Melhor esforço: o STJ cita o nome entre aspas (conferido sem diferenciar maiúsculas).
        if (root.TryGetProperty("property", out var property))
        {
            Assert.Equal("name", property.GetString(), ignoreCase: true);
        }
    }

    [Fact]
    public async Task Broken_json_is_400_malformed()
    {
        var response = await Client().PostAsync("/api/products", TestJson.Body("""{"name":"""));

        var root = await AssertInvalidJson(response, "malformed", "/api/products");
        Assert.False(root.TryGetProperty("property", out _));
    }

    [Fact]
    public async Task Wrong_type_is_400_malformed()
    {
        var response = await Client().PostAsync("/api/products",
            TestJson.Body("""{"name":"Teclado","sku":"KB-001","price":"caro","stock":10}"""));

        await AssertInvalidJson(response, "malformed", "/api/products");
    }

    [Fact]
    public async Task Put_is_strict_too()
    {
        var response = await Client().PutAsync("/api/products/665f1f77bcf86cd799439011",
            TestJson.Body("""{"name":"Teclado","sku":"KB-001","price":199.90,"stock":10,"color":"preto"}"""));

        await AssertInvalidJson(response, "unknown-property", "/api/products/665f1f77bcf86cd799439011");
    }

    [Fact]
    public async Task Validation_errors_keep_the_validation_problem()
    {
        // JSON válido e sem propriedade estranha: quem reclama é a validação (DataAnnotations), não o JSON.
        var response = await Client().PostAsync("/api/products",
            TestJson.Body("""{"name":null,"sku":"KB-001","price":199.90,"stock":10}"""));

        var root = await AssertProblem(response, HttpStatusCode.BadRequest);
        Assert.Equal("One or more validation errors occurred.", root.GetProperty("title").GetString());
        Assert.Equal("name is required", root.GetProperty("errors").GetProperty("name")[0].GetString());
        Assert.False(root.TryGetProperty("reason", out _));
    }

    [Fact]
    public async Task Property_names_are_case_insensitive_here_unlike_jackson()
    {
        // PEGADINHA (diferença real, NÃO alinhada): JsonSerializerDefaults.Web liga PropertyNameCaseInsensitive.
        // {"NAME":...} é aceito aqui; no Spring/Jackson é propriedade desconhecida (400).
        var response = await Client().PostAsync("/api/products",
            TestJson.Body("""{"NAME":"Teclado","SKU":"KB-001","Price":199.90,"stock":10}"""));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }
}
