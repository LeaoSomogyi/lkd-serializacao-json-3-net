using Lkd.SerializacaoJson.Api.Shipping;
using Lkd.SerializacaoJson.Api.Vendor;

namespace Lkd.SerializacaoJson.Api.Dtos;

/// <summary>
/// Peça 1 — um objeto "rico" para mostrar a configuração global do serializador de uma vez só.
/// A ordem de declaração é a ordem do JSON (igual ao record Java).
/// </summary>
/// <param name="DiscountPrice">Sempre <c>null</c>: some do JSON (<c>WhenWritingNull</c>).</param>
/// <param name="Availability">Enum: <c>"LOW_STOCK"</c> (converter com <c>SnakeCaseUpper</c>).</param>
/// <param name="CreatedAt"><see cref="DateTime"/> UTC: <c>"2026-12-11T12:00:00.123Z"</c>.</param>
/// <param name="ReleaseDate"><see cref="DateOnly"/>: <c>"2026-12-11"</c> (nativo desde o .NET 7).</param>
/// <param name="Shipping">Lista POLIMÓRFICA (peça 2): o discriminador <c>type</c> sai primeiro em cada item.</param>
/// <param name="Supplier">Classe "de terceiro" com o "mix-in" (peça 4): <c>{"name":...,"country":...}</c>.</param>
public sealed record ShowcaseResponse(
    string Id,
    string Name,
    string Sku,
    decimal Price,
    decimal? DiscountPrice,
    Availability Availability,
    DateTime CreatedAt,
    DateOnly ReleaseDate,
    IReadOnlyList<string> Tags,
    Dimensions Dimensions,
    IReadOnlyDictionary<string, string> Attributes,
    IReadOnlyList<ShippingOption> Shipping,
    VendorInfo Supplier);
