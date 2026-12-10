using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Lkd.SerializacaoJson.Api.Json;
using Lkd.SerializacaoJson.Tests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace Lkd.SerializacaoJson.Tests;

/// <summary>Peça 4: JSON View à mão (atributo + modifier + filtro de resultado + cache por view).</summary>
public sealed class JsonViewTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private async Task<string> CreateProductAsync(string sku)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-Api-Key", ApiFactory.ApiKey);
        var response = await client.PostAsJsonAsync("/api/products", new { name = "Teclado", sku, price = 199.90m, stock = 10 });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = await response.Content.ReadFromJsonAsync<ProductDto>();
        return created!.Id;
    }

    [Fact]
    public async Task Summary_has_only_id_name_and_price()
    {
        var id = await CreateProductAsync("KB-VIEW-1");

        var response = await factory.CreateClient().GetAsync("/api/products/summary?limit=1000");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);
        var raw = await response.Content.ReadAsStringAsync();
        using var json = JsonDocument.Parse(raw);
        Assert.Equal(JsonValueKind.Array, json.RootElement.ValueKind);
        Assert.NotEmpty(json.RootElement.EnumerateArray());
        foreach (var item in json.RootElement.EnumerateArray())
        {
            Assert.Equal(new[] { "id", "name", "price" }, TestJson.Keys(item));
        }

        Assert.Contains(json.RootElement.EnumerateArray(), item => item.GetProperty("id").GetString() == id);
        Assert.Contains($"{{\"id\":\"{id}\",\"name\":\"Teclado\",\"price\":199.90}}", raw);
    }

    [Fact]
    public async Task Without_a_view_the_same_dto_is_complete()
    {
        var id = await CreateProductAsync("KB-VIEW-2");

        using var list = JsonDocument.Parse(await factory.CreateClient().GetStringAsync("/api/products"));
        foreach (var item in list.RootElement.EnumerateArray())
        {
            Assert.Equal(new[] { "createdAt", "id", "name", "price", "sku", "stock" }, TestJson.Keys(item));
        }

        using var one = JsonDocument.Parse(await factory.CreateClient().GetStringAsync($"/api/products/{id}"));
        Assert.Equal(6, one.RootElement.EnumerateObject().Count());
    }

    [Fact]
    public async Task Summary_respects_the_limit_and_is_not_mistaken_for_an_id()
    {
        await CreateProductAsync("KB-VIEW-3");
        await CreateProductAsync("KB-VIEW-4");

        // Rota literal "summary" ganha de "{id}" (senão seria 404 "Product 'summary' was not found.").
        using var json = JsonDocument.Parse(await factory.CreateClient().GetStringAsync("/api/products/summary?limit=1"));
        Assert.Single(json.RootElement.EnumerateArray());
    }

    [Fact]
    public async Task View_options_are_created_once_and_reused()
    {
        await CreateProductAsync("KB-VIEW-5");
        var cache = factory.Services.GetRequiredService<JsonViewOptionsCache>();

        var first = await factory.CreateClient().GetAsync("/api/products/summary");
        var afterFirst = cache.For(typeof(Views.Summary));
        var second = await factory.CreateClient().GetAsync("/api/products/summary");

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        // Mesma instância (o cache de metadados do STJ sobrevive entre requisições) e só UMA entrada.
        Assert.Same(afterFirst, cache.For(typeof(Views.Summary)));
        Assert.Equal(1, cache.Count);
        Assert.True(afterFirst.IsReadOnly);
    }
}
