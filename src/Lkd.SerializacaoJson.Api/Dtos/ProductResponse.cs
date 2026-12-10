using Lkd.SerializacaoJson.Api.Json;

namespace Lkd.SerializacaoJson.Api.Dtos;

/// <summary>
/// Representação pública do produto. Serializado em camelCase (padrão do ASP.NET Core):
/// <c>{ "id", "name", "sku", "price", "stock", "createdAt" }</c>.
/// </summary>
/// <remarks>
/// Peça 4: cada propriedade declara a sua view (<see cref="JsonViewAttribute"/>, atributo DA APLICAÇÃO).
/// <c>id</c>, <c>name</c> e <c>price</c> estão em <see cref="Views.Summary"/>; o resto só em <see cref="Views.Detail"/>.
/// Sem view ativa (<c>GET /api/products</c>, <c>/{id}</c>, <c>/stream</c>) o atributo é ignorado e tudo sai.
/// O alvo <c>property:</c> é obrigatório num record posicional.
/// </remarks>
public sealed record ProductResponse(
    [property: JsonView(typeof(Views.Summary))] string Id,
    [property: JsonView(typeof(Views.Summary))] string Name,
    [property: JsonView(typeof(Views.Detail))] string Sku,
    [property: JsonView(typeof(Views.Summary))] decimal Price,
    [property: JsonView(typeof(Views.Detail))] int Stock,
    [property: JsonView(typeof(Views.Detail))] DateTime CreatedAt);
