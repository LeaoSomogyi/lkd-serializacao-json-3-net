using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Lkd.SerializacaoJson.Tests.Infrastructure;

namespace Lkd.SerializacaoJson.Tests;

/// <summary>Peça 5: <c>IAsyncEnumerable&lt;T&gt;</c> escrito em streaming pelo formatter do MVC.</summary>
public sealed class StreamTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private async Task<List<string>> CreateProductsAsync(int count)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-Api-Key", ApiFactory.ApiKey);
        var ids = new List<string>();
        for (var i = 0; i < count; i++)
        {
            var response = await client.PostAsJsonAsync("/api/products",
                new { name = $"Produto {i}", sku = $"ST-{i}", price = 10.50m, stock = i });
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            ids.Add((await response.Content.ReadFromJsonAsync<ProductDto>())!.Id);
        }

        return ids;
    }

    [Fact]
    public async Task Stream_returns_the_complete_objects_as_a_json_array()
    {
        var ids = await CreateProductsAsync(3);

        var response = await factory.CreateClient().GetAsync("/api/products/stream?limit=1000");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);
        var raw = await response.Content.ReadAsStringAsync();
        Assert.StartsWith("[", raw);
        Assert.Contains("\"price\":10.50", raw);

        using var json = JsonDocument.Parse(raw);
        var items = json.RootElement.EnumerateArray().ToList();
        foreach (var item in items)
        {
            Assert.Equal(new[] { "createdAt", "id", "name", "price", "sku", "stock" }, TestJson.Keys(item));
        }

        foreach (var id in ids)
        {
            Assert.Contains(items, item => item.GetProperty("id").GetString() == id);
        }
    }

    [Fact]
    public async Task Stream_respects_the_limit_and_orders_by_id()
    {
        await CreateProductsAsync(3);

        using var json = JsonDocument.Parse(await factory.CreateClient().GetStringAsync("/api/products/stream?limit=2"));
        var ids = json.RootElement.EnumerateArray().Select(item => item.GetProperty("id").GetString()!).ToList();

        Assert.Equal(2, ids.Count);
        Assert.Equal(ids.Order(StringComparer.Ordinal), ids);
    }

    [Theory]
    [InlineData("0", 1)]      // abaixo do mínimo -> 1
    [InlineData("-5", 1)]
    public async Task Limit_out_of_range_is_clamped_not_rejected(string limit, int expected)
    {
        await CreateProductsAsync(2);

        var response = await factory.CreateClient().GetAsync($"/api/products/stream?limit={limit}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(expected, json.RootElement.GetArrayLength());
    }

    [Fact]
    public async Task Stream_and_list_have_the_same_items()
    {
        await CreateProductsAsync(2);
        var client = factory.CreateClient();

        var list = await client.GetFromJsonAsync<ProductDto[]>("/api/products");
        var stream = await client.GetFromJsonAsync<ProductDto[]>("/api/products/stream?limit=1000");

        Assert.Equal(
            list!.OrderBy(p => p.Id, StringComparer.Ordinal),
            stream!);
    }
}
