using Lkd.SerializacaoJson.Api.Domain;
using Lkd.SerializacaoJson.Api.Json;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace Lkd.SerializacaoJson.Api.Web;

/// <summary>
/// Tratamento global de exceções → ProblemDetails (RFC 9457). Equivalente ao <c>@RestControllerAdvice</c>.
/// </summary>
/// <remarks>
/// <para>
/// <b>PEGADINHA da peça 2:</b> polimorfismo SEM discriminador (<c>{"days":1,"fee":9.9}</c>) faz o System.Text.Json
/// tentar instanciar a base ABSTRATA <c>ShippingOption</c> e lançar <see cref="NotSupportedException"/> — e não
/// <c>JsonException</c>. O input formatter do MVC só converte <c>JsonException</c> em erro de ModelState, então essa
/// exceção atravessa o model binding e chegaria aqui como 500. Tratamos: 400 "Invalid JSON" com
/// <c>reason: "unknown-type"</c> (o mesmo que o Jackson devolve com <c>InvalidTypeIdException</c>).
/// </para>
/// <para>
/// .NET 10: quando um <c>IExceptionHandler</c> retorna <c>true</c>, o middleware não emite o log padrão
/// da exceção — por isso o log é feito aqui.
/// </para>
/// </remarks>
public sealed class GlobalExceptionHandler(
    IProblemDetailsService problemDetailsService,
    ILogger<GlobalExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        // O logging scope do CorrelationIdMiddleware já fechou quando a exceção chega aqui: reabrimos.
        using (logger.BeginScope("CorrelationId:{CorrelationId}", CorrelationIdMiddleware.Get(httpContext)))
        {
            var problem = exception switch
            {
                ProductNotFoundException notFound => new ProblemDetails
                {
                    Type = ProblemTypes.NotFound,
                    Status = StatusCodes.Status404NotFound,
                    Title = "Product not found",
                    Detail = notFound.Message,
                },
                _ when JsonErrorClassifier.IsDeserializationNotSupported(exception) => InvalidJson(JsonErrorClassifier.UnknownType),
                _ => new ProblemDetails
                {
                    Type = ProblemTypes.InternalServerError,
                    Status = StatusCodes.Status500InternalServerError,
                    Title = "Internal Server Error",
                    // Nunca vazar stack trace / mensagem interna para o cliente.
                    Detail = "An unexpected error occurred.",
                },
            };

            if (problem.Status == StatusCodes.Status500InternalServerError)
            {
                logger.LogError(exception, "Exceção não tratada em {Method} {Path}",
                    httpContext.Request.Method, httpContext.Request.Path.Value);
            }
            else
            {
                logger.LogWarning("{ExceptionType}: {Message}", exception.GetType().Name, exception.Message);
            }

            httpContext.Response.StatusCode = problem.Status!.Value;

            // O IProblemDetailsService escreve application/problem+json e aplica o
            // CustomizeProblemDetails (correlationId, instance) configurado no Program.cs.
            return await problemDetailsService.TryWriteAsync(new ProblemDetailsContext
            {
                HttpContext = httpContext,
                ProblemDetails = problem,
                Exception = exception,
            });
        }
    }

    private static ProblemDetails InvalidJson(string reason)
    {
        var problem = new ProblemDetails
        {
            Type = ProblemTypes.BadRequest,
            Status = StatusCodes.Status400BadRequest,
            Title = JsonErrorClassifier.Title,
            Detail = JsonErrorClassifier.Detail,
        };
        problem.Extensions["reason"] = reason;
        return problem;
    }
}
