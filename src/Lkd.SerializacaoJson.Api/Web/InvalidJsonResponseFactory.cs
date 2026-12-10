using System.Text.Json;
using Lkd.SerializacaoJson.Api.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace Lkd.SerializacaoJson.Api.Web;

/// <summary>
/// Peça 3 — substitui o <c>InvalidModelStateResponseFactory</c> padrão do <c>[ApiController]</c>.
/// </summary>
/// <remarks>
/// <para>
/// Quando o corpo não é um JSON válido PARA ESTE ENDPOINT, o <c>SystemTextJsonInputFormatter</c> captura a
/// <see cref="JsonException"/> e coloca a mensagem no <c>ModelState</c> sob a chave do caminho JSON
/// (<c>"$.color"</c>, <c>"$"</c>...). De brinde, o MVC ainda acrescenta "The request field is required." para o
/// parâmetro do corpo. Aqui: se há algum erro vindo do JSON, a resposta é o 400 <c>"Invalid JSON"</c> com
/// <c>reason</c>; senão, o 400 de validação padrão (mesmo formato dos posts anteriores).
/// </para>
/// <para>
/// No Spring o caminho é outro: <c>HttpMessageNotReadableException</c> no <c>@RestControllerAdvice</c>, com a
/// exceção do Jackson (tipada) na cadeia de causas.
/// </para>
/// </remarks>
public static class InvalidJsonResponseFactory
{
    public static IActionResult Create(ActionContext context)
    {
        var httpContext = context.HttpContext;
        var factory = httpContext.RequestServices.GetRequiredService<ProblemDetailsFactory>();

        var jsonMessage = FindJsonErrorMessage(context.ModelState);
        if (jsonMessage is null)
        {
            // O mesmo que o ApiBehaviorOptions padrão faz: ValidationProblemDetails (errors em camelCase).
            var validation = factory.CreateValidationProblemDetails(httpContext, context.ModelState);
            return new BadRequestObjectResult(validation) { ContentTypes = { "application/problem+json" } };
        }

        var error = JsonErrorClassifier.Classify(jsonMessage);
        var problem = factory.CreateProblemDetails(
            httpContext,
            statusCode: StatusCodes.Status400BadRequest,
            title: JsonErrorClassifier.Title,
            type: ProblemTypes.BadRequest,
            detail: JsonErrorClassifier.Detail);

        problem.Extensions["reason"] = error.Reason;
        if (error.Property is not null)
        {
            problem.Extensions["property"] = error.Property;
        }

        return new BadRequestObjectResult(problem) { ContentTypes = { "application/problem+json" } };
    }

    /// <summary>
    /// A mensagem do primeiro erro que veio do JSON: chave começando com <c>$</c> (caminho JSON) ou exceção
    /// <see cref="JsonException"/> guardada no erro. <c>null</c> = só erros de validação.
    /// </summary>
    public static string? FindJsonErrorMessage(ModelStateDictionary modelState)
    {
        foreach (var (key, entry) in modelState)
        {
            if (entry is null)
            {
                continue;
            }

            foreach (var error in entry.Errors)
            {
                // NotSupportedException: hoje ela NÃO chega aqui (atravessa o model binding e é tratada no
                // GlobalExceptionHandler); a checagem é só um seguro caso o formatter passe a capturá-la.
                var fromJson = key.StartsWith('$')
                    || error.Exception is JsonException or NotSupportedException
                    || error.Exception?.InnerException is JsonException or NotSupportedException;

                if (fromJson)
                {
                    return string.IsNullOrEmpty(error.ErrorMessage)
                        ? error.Exception?.Message ?? string.Empty
                        : error.ErrorMessage;
                }
            }
        }

        return null;
    }
}
