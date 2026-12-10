using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using System.Text.Unicode;
using Lkd.SerializacaoJson.Api.Json;

namespace Lkd.SerializacaoJson.Api.Configuration;

/// <summary>
/// Peça 1 — <b>a configuração inteira do System.Text.Json</b> num lugar só. No Spring, metade disso é YAML
/// (<c>spring.jackson.*</c>); aqui é C#, linha a linha, em cima das <see cref="JsonSerializerOptions"/>.
/// </summary>
/// <remarks>
/// <para>
/// O ponto de partida do MVC já é o <c>JsonSerializerDefaults.Web</c>: camelCase,
/// <c>PropertyNameCaseInsensitive = true</c> e <c>NumberHandling = AllowReadingFromString</c>.
/// </para>
/// <para>
/// .NET 10 traz o preset <c>JsonSerializerOptions.Strict</c> (<c>AllowDuplicateProperties = false</c>,
/// <c>UnmappedMemberHandling = Disallow</c>, <c>PropertyNameCaseInsensitive = false</c>,
/// <c>RespectNullableAnnotations = true</c>, <c>RespectRequiredConstructorParameters = true</c>). Ele NÃO pode ser
/// atribuído às opções do MVC: é uma instância CONGELADA (read-only) e o MVC já tem a sua própria instância, que a
/// gente só pode alterar. Então copiamos as duas opções que interessam a este post.
/// </para>
/// </remarks>
public static class JsonConfiguration
{
    /// <summary>
    /// <c>builder.Services.AddControllers().AddLkdJson();</c> — aplica <see cref="Apply"/> às opções do MVC
    /// (entrada dos controllers e saída do <c>ObjectResult</c>) E às opções "HTTP" (as do
    /// <c>Microsoft.AspNetCore.Http.Json.JsonOptions</c>, usadas pelo gerador de OpenAPI e pelo writer de
    /// ProblemDetails do <c>IExceptionHandler</c>), para o documento e os erros falarem o mesmo JSON.
    /// </summary>
    public static IMvcBuilder AddLkdJson(this IMvcBuilder mvc)
    {
        mvc.AddJsonOptions(options => Apply(options.JsonSerializerOptions));
        mvc.Services.ConfigureHttpJsonOptions(options => Apply(options.SerializerOptions));

        // Peça 4: uma JsonSerializerOptions por VIEW, criada uma vez e reaproveitada.
        mvc.Services.AddSingleton<JsonViewOptionsCache>();
        return mvc;
    }

    /// <summary>
    /// As regras globais. Público para os testes montarem as MESMAS opções fora do MVC
    /// (<c>Apply(new JsonSerializerOptions(JsonSerializerDefaults.Web))</c>).
    /// </summary>
    public static JsonSerializerOptions Apply(JsonSerializerOptions options)
    {
        // null omitido na saída (discountPrice some). Jackson: spring.jackson.default-property-inclusion: non_null
        options.DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull;

        // Enum como string UPPER_SNAKE: LowStock -> "LOW_STOCK". SEM isto o STJ escreve o NÚMERO (1).
        // Jackson: padrão (nome da constante Java, que já é LOW_STOCK).
        options.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.SnakeCaseUpper));

        // Acentos sem escape ("mecânico" e não "mecânico"). O padrão do STJ escapa TUDO fora do ASCII.
        // Mesmo com UnicodeRanges.All ele continua escapando < > & ' + (HTML-sensíveis): é o encoder "seguro".
        // NÃO usamos JavaScriptEncoder.UnsafeRelaxedJsonEscaping: ele também deixaria passar < > & sem escape,
        // o que abre espaço para XSS se esse JSON for parar dentro de um HTML.
        options.Encoder = JavaScriptEncoder.Create(UnicodeRanges.All);

        // Peça 3 — entrada estrita.
        // Propriedade desconhecida -> JsonException (.NET 8+). Jackson: fail-on-unknown-properties: true
        options.UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow;
        // Propriedade duplicada -> JsonException (NOVO no .NET 10; o padrão é "a última vence").
        // Jackson: StreamReadFeature.STRICT_DUPLICATE_DETECTION
        options.AllowDuplicateProperties = false;

        // Peça 2 — discriminador "type" em qualquer posição do objeto (.NET 9+). Sem isto, {"days":2,"type":"express"}
        // falha: por padrão o STJ exige os metadados ($type/type) como PRIMEIRA propriedade. Jackson: aceita por padrão.
        options.AllowOutOfOrderMetadataProperties = true;

        // NÃO ligamos RespectNullableAnnotations (do preset Strict): o "name": null do POST viraria
        // "Invalid JSON" em vez do 400 de validação com "name is required".

        // Peça 4 — "mix-in" à mão: um modifier no resolver de contratos, que vale para TODA a serialização.
        // As views (JsonViewOptionsCache) partem DESTE resolver, então o mix-in continua valendo dentro delas.
        options.TypeInfoResolver = (options.TypeInfoResolver ?? new DefaultJsonTypeInfoResolver())
            .WithAddedModifier(VendorInfoContract.Apply);

        return options;
    }
}
