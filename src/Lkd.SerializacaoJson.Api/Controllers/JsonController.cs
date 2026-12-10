using Lkd.SerializacaoJson.Api.Dtos;
using Lkd.SerializacaoJson.Api.Services;
using Lkd.SerializacaoJson.Api.Shipping;
using Microsoft.AspNetCore.Mvc;

namespace Lkd.SerializacaoJson.Api.Controllers;

/// <summary>Peças 1 e 2: o serializador em ação, sem banco.</summary>
[ApiController]
[Route("api/json")]
public sealed class JsonController(ShowcaseService showcaseService, ShippingService shippingService) : ControllerBase
{
    /// <summary>
    /// Peça 1 — objeto fixo com acentos, enum, <c>null</c>, datas, decimal, mapa, aninhado, lista polimórfica e o
    /// "mix-in" do fornecedor. Mesmo JSON do repo Java.
    /// </summary>
    [HttpGet("showcase")]
    public ActionResult<ShowcaseResponse> Showcase() => Ok(showcaseService.Get());

    /// <summary>
    /// Peça 2 — lê um <see cref="ShippingOption"/> polimórfico (<c>"type": "express" | "pickup"</c>, em qualquer
    /// posição) e devolve a cotação. Tipo desconhecido ou ausente: 400 <c>"Invalid JSON"</c>, <c>reason: "unknown-type"</c>.
    /// </summary>
    [HttpPost("shipping/quote")]
    public ActionResult<QuoteResponse> Quote([FromBody] ShippingOption option) => Ok(shippingService.Quote(option));
}
