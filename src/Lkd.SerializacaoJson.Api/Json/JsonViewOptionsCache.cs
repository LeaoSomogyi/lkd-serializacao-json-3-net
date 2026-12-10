using System.Collections.Concurrent;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Microsoft.Extensions.Options;
using MvcJsonOptions = Microsoft.AspNetCore.Mvc.JsonOptions;

namespace Lkd.SerializacaoJson.Api.Json;

/// <summary>
/// Peça 4 (à mão) — UMA <see cref="JsonSerializerOptions"/> por view, criada na primeira requisição e reaproveitada.
/// </summary>
/// <remarks>
/// <para>
/// <b>PEGADINHA de performance:</b> o System.Text.Json guarda o contrato de cada tipo (o <c>JsonTypeInfo</c>,
/// montado por reflexão) DENTRO da instância de <see cref="JsonSerializerOptions"/>. Criar
/// <c>new JsonSerializerOptions(...)</c> por requisição joga esse cache fora e refaz a reflexão a cada chamada.
/// Daí o <see cref="ConcurrentDictionary{TKey,TValue}"/> num singleton.
/// </para>
/// <para>
/// Cada opção é uma CÓPIA das opções do MVC (mesmo encoder, enum como string, null omitido...) com o resolver do
/// MVC (que já tem o "mix-in" do <c>VendorInfo</c>) + o modifier da view.
/// </para>
/// </remarks>
public sealed class JsonViewOptionsCache(IOptions<MvcJsonOptions> mvcJsonOptions)
{
    private readonly ConcurrentDictionary<Type, JsonSerializerOptions> _cache = new();

    /// <summary>Quantas views já têm opções criadas (usado nos testes).</summary>
    public int Count => _cache.Count;

    public JsonSerializerOptions For(Type view) => _cache.GetOrAdd(view, Create);

    private JsonSerializerOptions Create(Type view)
    {
        var mvcOptions = mvcJsonOptions.Value.JsonSerializerOptions;
        var baseResolver = mvcOptions.TypeInfoResolver ?? new DefaultJsonTypeInfoResolver();

        var options = new JsonSerializerOptions(mvcOptions)
        {
            TypeInfoResolver = baseResolver.WithAddedModifier(JsonViewModifier.For(view)),
        };

        // Congela: ninguém altera depois que entrou no cache (e o STJ não precisa checar a cada uso).
        options.MakeReadOnly();
        return options;
    }
}
