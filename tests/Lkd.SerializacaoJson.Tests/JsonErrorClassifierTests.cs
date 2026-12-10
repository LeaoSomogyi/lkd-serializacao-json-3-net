using System.Text.Json;
using Lkd.SerializacaoJson.Api.Dtos;
using Lkd.SerializacaoJson.Api.Json;
using Lkd.SerializacaoJson.Api.Shipping;
using Lkd.SerializacaoJson.Api.Web;
using Lkd.SerializacaoJson.Tests.Infrastructure;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace Lkd.SerializacaoJson.Tests;

/// <summary>
/// Peça 3: a classificação depende do TEXTO das mensagens do System.Text.Json. As mensagens aqui são geradas pelo
/// próprio STJ (com as opções da API), nunca copiadas: se o .NET mudar o texto, estes testes quebram primeiro.
/// </summary>
public sealed class JsonErrorClassifierTests
{
    private static readonly JsonSerializerOptions Options = TestJson.LkdOptions();

    private static JsonException ThrowsJson<T>(string json) =>
        Assert.ThrowsAny<JsonException>(() => JsonSerializer.Deserialize<T>(json, Options));

    [Fact]
    public void Unknown_property()
    {
        var error = JsonErrorClassifier.Classify(ThrowsJson<ProductRequest>("""{"name":"Teclado","color":"preto"}""").Message);

        Assert.Equal(JsonErrorClassifier.UnknownProperty, error.Reason);
        Assert.Equal("color", error.Property);
    }

    [Fact]
    public void Duplicate_property()
    {
        var exception = ThrowsJson<ProductRequest>("""{"name":"Teclado","name":"Mouse"}""");
        var error = JsonErrorClassifier.Classify(exception.Message);

        Assert.Equal(JsonErrorClassifier.DuplicateProperty, error.Reason);
        Assert.Equal("name", error.Property, ignoreCase: true);
    }

    [Fact]
    public void Unknown_discriminator()
    {
        var error = JsonErrorClassifier.Classify(ThrowsJson<ShippingOption>("""{"type":"drone","days":1}""").Message);

        Assert.Equal(JsonErrorClassifier.UnknownType, error.Reason);
        Assert.Null(error.Property);
    }

    [Fact]
    public void Missing_discriminator_ends_as_unknown_type()
    {
        // O esperado é NotSupportedException (base abstrata), tratada no GlobalExceptionHandler. Se uma versão do
        // .NET passar a lançar JsonException, o caminho vira o ModelState e a classificação pela mensagem.
        var exception = Assert.ThrowsAny<Exception>(() => JsonSerializer.Deserialize<ShippingOption>("""{"days":1,"fee":9.90}""", Options));

        if (exception is NotSupportedException)
        {
            Assert.True(JsonErrorClassifier.IsDeserializationNotSupported(exception), exception.ToString());
        }
        else
        {
            Assert.IsAssignableFrom<JsonException>(exception);
            Assert.Equal(JsonErrorClassifier.UnknownType, JsonErrorClassifier.Classify(exception.Message).Reason);
        }
    }

    [Theory]
    [InlineData("""{"name":""")]
    [InlineData("""{"name":"Teclado",}""")]
    [InlineData("""{"price":"caro"}""")]
    [InlineData("""[1,2]""")]
    public void Anything_else_is_malformed(string json)
    {
        var error = JsonErrorClassifier.Classify(ThrowsJson<ProductRequest>(json).Message);

        Assert.Equal(JsonErrorClassifier.Malformed, error.Reason);
        Assert.Null(error.Property);
    }

    [Fact]
    public void A_NotSupportedException_from_elsewhere_is_not_a_json_error()
    {
        Assert.False(JsonErrorClassifier.IsDeserializationNotSupported(new NotSupportedException("outra coisa")));
    }

    [Fact]
    public void ModelState_json_errors_win_over_the_required_body_error()
    {
        var modelState = new ModelStateDictionary();
        modelState.AddModelError("request", "The request field is required.");
        modelState.AddModelError("$.color", "The JSON property 'color' could not be mapped to any .NET member.");

        Assert.Equal(
            "The JSON property 'color' could not be mapped to any .NET member.",
            InvalidJsonResponseFactory.FindJsonErrorMessage(modelState));
    }

    [Fact]
    public void ModelState_with_only_validation_errors_has_no_json_error()
    {
        var modelState = new ModelStateDictionary();
        modelState.AddModelError("name", "name is required");

        Assert.Null(InvalidJsonResponseFactory.FindJsonErrorMessage(modelState));
    }
}
