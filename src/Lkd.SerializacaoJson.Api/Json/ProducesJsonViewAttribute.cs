using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Lkd.SerializacaoJson.Api.Json;

/// <summary>
/// Peça 4 (à mão) — o equivalente do <c>@JsonView(Views.Summary.class)</c> no método do controller do Spring.
/// </summary>
/// <remarks>
/// Filtro de RESULTADO: depois da action, troca o <see cref="ObjectResult"/> (200) por um <see cref="JsonResult"/>
/// serializado com as opções daquela view (cacheadas pelo <see cref="JsonViewOptionsCache"/>). Erros
/// (ProblemDetails, 4xx/5xx) passam intocados. No Spring, quem faz isso é o próprio conversor do MVC
/// (<c>JsonViewResponseBodyAdvice</c>): basta a anotação.
/// </remarks>
[AttributeUsage(AttributeTargets.Method | AttributeTargets.Class, AllowMultiple = false)]
public sealed class ProducesJsonViewAttribute(Type view) : Attribute, IAsyncResultFilter
{
    public Type View { get; } = view;

    public async Task OnResultExecutionAsync(ResultExecutingContext context, ResultExecutionDelegate next)
    {
        if (context.Result is ObjectResult { Value: not null } result
            && (result.StatusCode is null || result.StatusCode == StatusCodes.Status200OK))
        {
            var cache = context.HttpContext.RequestServices.GetRequiredService<JsonViewOptionsCache>();
            context.Result = new JsonResult(result.Value, cache.For(View))
            {
                StatusCode = StatusCodes.Status200OK,
            };
        }

        await next();
    }
}
