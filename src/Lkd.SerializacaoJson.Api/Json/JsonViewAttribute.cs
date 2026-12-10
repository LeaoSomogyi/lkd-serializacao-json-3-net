namespace Lkd.SerializacaoJson.Api.Json;

/// <summary>
/// Peça 4 (à mão) — o equivalente do <c>@JsonView</c> do Jackson. O System.Text.Json NÃO tem views:
/// este atributo é da aplicação e quem o interpreta é o <see cref="JsonViewModifier"/>.
/// </summary>
/// <remarks>
/// Em record posicional, use o alvo <c>property:</c> — <c>[property: JsonView(typeof(Views.Summary))] string Id</c> —
/// senão o atributo fica no PARÂMETRO do construtor e o resolver nunca o enxerga.
/// </remarks>
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field, AllowMultiple = false, Inherited = true)]
public sealed class JsonViewAttribute(Type view) : Attribute
{
    /// <summary>A view (classe marcadora de <see cref="Views"/>) a que a propriedade pertence.</summary>
    public Type View { get; } = view;
}
