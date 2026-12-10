using System.ComponentModel;
using System.Runtime.CompilerServices;
using Lkd.SerializacaoJson.Api.Dtos;
using Lkd.SerializacaoJson.Api.Json;
using Lkd.SerializacaoJson.Api.Services;
using Lkd.SerializacaoJson.Api.Web;
using Microsoft.AspNetCore.Mvc;

namespace Lkd.SerializacaoJson.Api.Controllers;

/// <summary>
/// CRUD do catálogo + peça 4 (<c>/summary</c>, JSON View à mão) + peça 5 (<c>/stream</c>, streaming pronto).
/// Leitura é pública; escrita exige <c>X-Api-Key</c> (<see cref="RequireApiKeyAttribute"/>).
/// </summary>
/// <remarks>
/// As rotas LITERAIS <c>summary</c> e <c>stream</c> têm precedência sobre <c>{id}</c> no roteamento por atributos
/// (segmento literal ganha de parâmetro), independentemente da ordem dos métodos.
/// </remarks>
[ApiController]
[Route("api/products")]
public sealed class ProductsController(IProductService productService) : ControllerBase
{
    private const string LimitDescription = "Quantidade máxima (padrão 100; ajustado ao intervalo [1, 1000]). Ordem por _id.";

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<ProductResponse>>> GetAll(CancellationToken cancellationToken)
    {
        var products = await productService.GetAllAsync(cancellationToken);
        return Ok(products);
    }

    /// <summary>
    /// Peça 4 — o MESMO <see cref="ProductResponse"/>, recortado pela view Summary: só <c>id</c>, <c>name</c>, <c>price</c>.
    /// No Spring: <c>@JsonView(Views.Summary.class)</c> no método. Aqui: um filtro de resultado da aplicação.
    /// </summary>
    [HttpGet("summary")]
    [ProducesJsonView(typeof(Views.Summary))]
    public async Task<ActionResult<IReadOnlyList<ProductResponse>>> Summary(
        [FromQuery, Description(LimitDescription)] int? limit,
        CancellationToken cancellationToken)
    {
        var products = await productService.GetFirstAsync(ProductService.ClampLimit(limit), cancellationToken);
        return Ok(products);
    }

    /// <summary>
    /// Peça 5 — <b>streaming pronto</b>: a action devolve <see cref="IAsyncEnumerable{T}"/> e o
    /// <c>SystemTextJsonOutputFormatter</c> escreve o array JSON item a item, à medida que o cursor do Mongo anda,
    /// sem bufferizar a lista inteira (desde o .NET 6).
    /// </summary>
    /// <remarks>
    /// O <c>await foreach</c> descarta o iterador do repository (e, com ele, o cursor do Mongo) no fim, se der erro
    /// ou se o cliente cair: o <see cref="CancellationToken"/> é o <c>HttpContext.RequestAborted</c>. Erro depois
    /// do primeiro byte NÃO vira ProblemDetails (o status 200 já foi enviado) — igual ao Java.
    /// No Spring, o mesmo endpoint é escrito à mão com <c>StreamingResponseBody</c> + <c>JsonGenerator</c>.
    /// </remarks>
    [HttpGet("stream")]
    [ProducesResponseType<ProductResponse[]>(StatusCodes.Status200OK)]
    public async IAsyncEnumerable<ProductResponse> Stream(
        [FromQuery, Description(LimitDescription)] int? limit,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        await foreach (var product in productService.StreamAsync(ProductService.ClampLimit(limit), cancellationToken))
        {
            yield return product;
        }
    }

    [HttpGet("{id}")]
    public async Task<ActionResult<ProductResponse>> GetById(string id, CancellationToken cancellationToken)
    {
        var product = await productService.GetByIdAsync(id, cancellationToken);
        return Ok(product);
    }

    [HttpPost]
    [RequireApiKey]
    // Só documentação: sem isto o OpenAPI anuncia "200" (ele lê a assinatura, não o corpo do método).
    [ProducesResponseType<ProductResponse>(StatusCodes.Status201Created)]
    public async Task<ActionResult<ProductResponse>> Create(
        [FromBody] ProductRequest request,
        CancellationToken cancellationToken)
    {
        var created = await productService.CreateAsync(request, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
    }

    [HttpPut("{id}")]
    [RequireApiKey]
    public async Task<ActionResult<ProductResponse>> Update(
        string id,
        [FromBody] ProductRequest request,
        CancellationToken cancellationToken)
    {
        var updated = await productService.UpdateAsync(id, request, cancellationToken);
        return Ok(updated);
    }

    [HttpDelete("{id}")]
    [RequireApiKey]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Delete(string id, CancellationToken cancellationToken)
    {
        await productService.DeleteAsync(id, cancellationToken);
        return NoContent();
    }
}
