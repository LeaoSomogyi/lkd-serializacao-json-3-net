using System.Reflection;
using System.Text.Json.Serialization.Metadata;
using Lkd.SerializacaoJson.Api.Vendor;

namespace Lkd.SerializacaoJson.Api.Json;

/// <summary>
/// Peça 4 (à mão) — o "mix-in" do .NET: mudar o JSON de uma classe que NÃO é sua (<see cref="VendorInfo"/>)
/// sem tocar nela. No Jackson: <c>@JacksonMixin(VendorInfo.class)</c> numa classe abstrata com
/// <c>@JsonProperty("name")</c> e <c>@JsonIgnore</c>.
/// </summary>
/// <remarks>
/// Registrado em <c>JsonConfiguration.Apply</c> com <c>WithAddedModifier</c>. O modifier é chamado para TODO tipo
/// que o resolver monta: o <c>if</c> do tipo é obrigatório.
/// </remarks>
public static class VendorInfoContract
{
    public static void Apply(JsonTypeInfo typeInfo)
    {
        if (typeInfo.Type != typeof(VendorInfo))
        {
            return;
        }

        for (var i = typeInfo.Properties.Count - 1; i >= 0; i--)
        {
            var property = typeInfo.Properties[i];

            // Compara pelo nome do MEMBRO C# (o Name do JsonPropertyInfo já vem em camelCase).
            var memberName = (property.AttributeProvider as MemberInfo)?.Name;

            if (memberName == nameof(VendorInfo.LegalName))
            {
                property.Name = "name";                      // @JsonProperty("name")
            }
            else if (memberName == nameof(VendorInfo.InternalCode))
            {
                typeInfo.Properties.RemoveAt(i);             // @JsonIgnore
            }
        }
    }
}
