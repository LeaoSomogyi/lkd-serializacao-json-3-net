using System.Text.Json.Serialization.Metadata;

namespace Lkd.SerializacaoJson.Api.Json;

/// <summary>
/// Peça 4 (à mão) — <i>contract customization</i>: um modifier de <see cref="IJsonTypeInfoResolver"/> que
/// tira da SAÍDA as propriedades fora da view ativa.
/// </summary>
/// <remarks>
/// <para>
/// Regra igual à do Jackson com <c>default-view-inclusion: false</c>: a propriedade entra se o tipo do seu
/// <see cref="JsonViewAttribute"/> é atribuível a partir da view ativa (<c>Summary</c> entra na view
/// <c>Detail</c>, porque <c>Detail : Summary</c>); propriedade SEM atributo fica SEMPRE de fora quando há uma view.
/// </para>
/// <para>
/// O modifier roda UMA vez por tipo, quando as <c>JsonSerializerOptions</c> montam o contrato; o resultado fica no
/// cache de metadados dessas opções. Por isso as opções de cada view são cacheadas (<see cref="JsonViewOptionsCache"/>).
/// </para>
/// </remarks>
public static class JsonViewModifier
{
    public static Action<JsonTypeInfo> For(Type activeView) => typeInfo =>
    {
        if (typeInfo.Kind != JsonTypeInfoKind.Object)
        {
            return;
        }

        foreach (var property in typeInfo.Properties)
        {
            if (!IsInView(property, activeView))
            {
                // "Nunca serializar" em vez de Properties.Remove(...): o ProductResponse é um record POSICIONAL e
                // o STJ casa cada parâmetro do construtor com uma propriedade do contrato. Tirar a propriedade da
                // lista pode quebrar esse casamento ("Each parameter in the deserialization constructor ... must
                // bind to an object property"). Escondida só na escrita, o efeito no JSON é o mesmo.
                property.ShouldSerialize = static (_, _) => false;
            }
        }
    };

    private static bool IsInView(JsonPropertyInfo property, Type activeView)
    {
        var attributes = property.AttributeProvider?.GetCustomAttributes(typeof(JsonViewAttribute), inherit: true);
        if (attributes is null)
        {
            return false;
        }

        foreach (var attribute in attributes)
        {
            if (attribute is JsonViewAttribute view && view.View.IsAssignableFrom(activeView))
            {
                return true;
            }
        }

        return false;
    }
}
