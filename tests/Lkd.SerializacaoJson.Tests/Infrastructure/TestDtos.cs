using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Lkd.SerializacaoJson.Api.Configuration;

namespace Lkd.SerializacaoJson.Tests.Infrastructure;

// DTOs do lado do "cliente" — propositalmente independentes dos DTOs da API,
// para que os testes validem o CONTRATO JSON e não a classe C#.

public sealed record ProductDto(string Id, string Name, string Sku, decimal Price, int Stock, DateTime CreatedAt);

public sealed record HealthDto(string Status, string Stack);

public static class TestJson
{
    /// <summary>As MESMAS opções da API, montadas fora do MVC (para testes unitários do serializador).</summary>
    public static JsonSerializerOptions LkdOptions() =>
        JsonConfiguration.Apply(new JsonSerializerOptions(JsonSerializerDefaults.Web));

    /// <summary>Corpo JSON CRU (o teste controla cada byte: duplicadas, ordem, JSON quebrado).</summary>
    public static StringContent Body(string json)
    {
        var content = new StringContent(json, Encoding.UTF8);
        content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
        return content;
    }

    /// <summary>As chaves de um objeto JSON, em ordem alfabética (como o <c>keys</c> do jq).</summary>
    public static string[] Keys(JsonElement element) =>
        element.EnumerateObject().Select(p => p.Name).Order(StringComparer.Ordinal).ToArray();
}
