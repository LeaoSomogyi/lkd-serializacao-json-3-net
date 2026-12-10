using System.Text.Json;
using System.Text.RegularExpressions;

namespace Lkd.SerializacaoJson.Api.Json;

/// <summary>Resultado da classificação: o <c>reason</c> do ProblemDetails e, quando der, a propriedade.</summary>
public sealed record JsonError(string Reason, string? Property);

/// <summary>
/// Peça 3 — transforma o erro do System.Text.Json num <c>reason</c> fixo do contrato:
/// <c>unknown-property</c> | <c>duplicate-property</c> | <c>unknown-type</c> | <c>malformed</c>.
/// </summary>
/// <remarks>
/// <para>
/// <b>É conteúdo do post:</b> no Spring a exceção tem TIPO (<c>UnrecognizedPropertyException</c>,
/// <c>InvalidTypeIdException</c>...). No ASP.NET Core o input formatter captura a <see cref="JsonException"/> e o
/// erro chega ao <c>ModelState</c> como TEXTO (a mensagem do STJ, porque
/// <c>JsonOptions.AllowInputFormatterExceptionMessages</c> é <c>true</c> por padrão). A classificação, então,
/// depende das mensagens — e os testes as geram com o próprio STJ, para quebrar se a mensagem mudar.
/// </para>
/// <para>Mensagens conhecidas (.NET 10):</para>
/// <list type="bullet">
///   <item><c>The JSON property 'color' could not be mapped to any .NET member contained in type '...'.</c></item>
///   <item><c>Duplicate property 'name' encountered during deserialization of type '...'.</c></item>
///   <item><c>Read unrecognized type discriminator id 'drone'.</c></item>
///   <item><c>Deserialization of interface or abstract types is not supported. Type '...'.</c> (sem discriminador;
///   é uma <see cref="NotSupportedException"/>, tratada no <c>GlobalExceptionHandler</c>)</item>
/// </list>
/// </remarks>
public static partial class JsonErrorClassifier
{
    public const string UnknownProperty = "unknown-property";
    public const string DuplicateProperty = "duplicate-property";
    public const string UnknownType = "unknown-type";
    public const string Malformed = "malformed";

    public const string Title = "Invalid JSON";
    public const string Detail = "The request body is not valid JSON for this endpoint.";

    public static JsonError Classify(string? message)
    {
        message ??= string.Empty;

        if (message.Contains("could not be mapped", StringComparison.OrdinalIgnoreCase))
        {
            return new JsonError(UnknownProperty, FirstQuoted(message));
        }

        if (message.Contains("duplicate", StringComparison.OrdinalIgnoreCase))
        {
            // "Duplicate properties not allowed..." (dicionários) não traz o nome: property fica ausente.
            return new JsonError(DuplicateProperty, FirstQuoted(message));
        }

        if (message.Contains("type discriminator", StringComparison.OrdinalIgnoreCase)
            || message.Contains("abstract type", StringComparison.OrdinalIgnoreCase))
        {
            return new JsonError(UnknownType, null);
        }

        return new JsonError(Malformed, null);
    }

    /// <summary>
    /// <see cref="NotSupportedException"/> lançada pelo próprio System.Text.Json durante a leitura do corpo
    /// (o caso clássico: polimorfismo SEM discriminador cai na base abstrata). O input formatter do MVC só
    /// converte <see cref="JsonException"/> em erro de ModelState: esta exceção sobe e viraria 500.
    /// </summary>
    public static bool IsDeserializationNotSupported(Exception exception) =>
        exception is NotSupportedException
        && (string.Equals(exception.Source, "System.Text.Json", StringComparison.Ordinal)
            || (exception.StackTrace?.Contains("System.Text.Json", StringComparison.Ordinal) ?? false));

    private static string? FirstQuoted(string message)
    {
        var match = Quoted().Match(message);
        return match.Success && match.Groups[1].Value.Length > 0 ? match.Groups[1].Value : null;
    }

    [GeneratedRegex("'([^']*)'")]
    private static partial Regex Quoted();
}
