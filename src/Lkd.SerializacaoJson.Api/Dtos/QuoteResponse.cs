using Lkd.SerializacaoJson.Api.Shipping;

namespace Lkd.SerializacaoJson.Api.Dtos;

/// <summary>
/// Resposta do <c>POST /api/json/shipping/quote</c>.
/// <see cref="Option"/> é declarado com o tipo BASE: é isso que faz o STJ escrever o discriminador
/// (<c>{"type":"express",...}</c>). Declarado como <c>ExpressShipping</c>, o <c>type</c> não sairia.
/// </summary>
public sealed record QuoteResponse(ShippingOption Option, string Summary);
