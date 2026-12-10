using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Lkd.SerializacaoJson.Api.Dtos;
using Lkd.SerializacaoJson.Api.Json;
using Lkd.SerializacaoJson.Api.Vendor;
using Lkd.SerializacaoJson.Tests.Infrastructure;

namespace Lkd.SerializacaoJson.Tests;

/// <summary>
/// Os "padrões" do System.Text.Json que o post cita, provados SEM o MVC: o que sai com as opções web puras e o que
/// muda com a configuração da série (<c>JsonConfiguration.Apply</c>).
/// </summary>
public sealed class SerializerDefaultsTests
{
    private static readonly JsonSerializerOptions WebDefaults = new(JsonSerializerDefaults.Web);

    [Fact]
    public void Without_the_converter_the_enum_is_a_number()
    {
        Assert.Equal("""{"availability":1}""", JsonSerializer.Serialize(new { availability = Availability.LowStock }, WebDefaults));
        Assert.Equal("""{"availability":"LOW_STOCK"}""", JsonSerializer.Serialize(new { availability = Availability.LowStock }, TestJson.LkdOptions()));
    }

    [Fact]
    public void Without_the_encoder_accents_are_escaped()
    {
        var plain = JsonSerializer.Serialize("Teclado mecânico", WebDefaults);
        Assert.Contains("mec\\u00E2nico", plain, StringComparison.OrdinalIgnoreCase);

        Assert.Equal("\"Teclado mecânico\"", JsonSerializer.Serialize("Teclado mecânico", TestJson.LkdOptions()));
    }

    [Fact]
    public void Even_with_UnicodeRanges_All_html_sensitive_chars_stay_escaped()
    {
        var json = JsonSerializer.Serialize("<b>&</b>", TestJson.LkdOptions());

        Assert.DoesNotContain("<", json);
        Assert.DoesNotContain("&", json);
        Assert.Contains("\\u003C", json, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Null_is_omitted_and_dates_are_iso()
    {
        var value = new
        {
            discountPrice = (decimal?)null,
            createdAt = new DateTime(2026, 12, 11, 12, 0, 0, 123, DateTimeKind.Utc),
            releaseDate = new DateOnly(2026, 12, 11),
            price = 199.90m,
        };

        Assert.Equal(
            """{"createdAt":"2026-12-11T12:00:00.123Z","releaseDate":"2026-12-11","price":199.90}""",
            JsonSerializer.Serialize(value, TestJson.LkdOptions()));
    }

    [Fact]
    public void Mixin_renames_and_hides_members_of_a_class_we_do_not_own()
    {
        var vendor = new VendorInfo { LegalName = "ACME Periféricos Ltda", Country = "BR", InternalCode = "ACME-7781" };

        Assert.Equal(
            """{"name":"ACME Periféricos Ltda","country":"BR"}""",
            JsonSerializer.Serialize(vendor, TestJson.LkdOptions()));

        // Sem o modifier, o contrato "natural" da classe:
        var natural = JsonSerializer.Serialize(vendor, WebDefaults);
        Assert.Contains("\"legalName\"", natural);
        Assert.Contains("\"internalCode\"", natural);
    }

    [Fact]
    public void View_modifier_cuts_the_same_dto_differently()
    {
        var product = new ProductResponse("665f1c2e8a1b2c3d4e5f6a7b", "Teclado", "KB-001", 199.90m, 10,
            new DateTime(2026, 12, 11, 12, 0, 0, 123, DateTimeKind.Utc));

        string Serialize(Type view)
        {
            var options = TestJson.LkdOptions();
            options.TypeInfoResolver = options.TypeInfoResolver!.WithAddedModifier(JsonViewModifier.For(view));
            return JsonSerializer.Serialize(product, options);
        }

        Assert.Equal("""{"id":"665f1c2e8a1b2c3d4e5f6a7b","name":"Teclado","price":199.90}""", Serialize(typeof(Views.Summary)));

        using var detail = JsonDocument.Parse(Serialize(typeof(Views.Detail)));
        Assert.Equal(new[] { "createdAt", "id", "name", "price", "sku", "stock" }, TestJson.Keys(detail.RootElement));
    }

    [Fact]
    public void Strict_preset_is_frozen_so_it_cannot_be_the_mvc_options()
    {
        var strict = JsonSerializerOptions.Strict;

        Assert.True(strict.IsReadOnly);
        Assert.False(strict.AllowDuplicateProperties);
        Assert.Equal(System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow, strict.UnmappedMemberHandling);
        Assert.Throws<InvalidOperationException>(() => strict.WriteIndented = true);
    }
}
