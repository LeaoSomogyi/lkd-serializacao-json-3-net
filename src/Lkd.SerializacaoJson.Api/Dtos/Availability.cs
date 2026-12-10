namespace Lkd.SerializacaoJson.Api.Dtos;

/// <summary>
/// Disponibilidade do produto. Em C# o enum é PascalCase; no JSON sai <c>"LOW_STOCK"</c> graças ao
/// <c>JsonStringEnumConverter(JsonNamingPolicy.SnakeCaseUpper)</c>. Sem o converter, sairia o NÚMERO <c>1</c>.
/// No Java, o nome da constante (<c>LOW_STOCK</c>) já é o JSON.
/// </summary>
public enum Availability
{
    InStock,
    LowStock,
    OutOfStock,
}
