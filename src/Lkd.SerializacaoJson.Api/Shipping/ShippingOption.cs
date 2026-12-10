using System.Text.Json.Serialization;

namespace Lkd.SerializacaoJson.Api.Shipping;

/// <summary>
/// Peça 2 — hierarquia polimórfica com discriminador <c>type</c>, 100% por atributos (.NET 7+).
/// Jackson: <c>@JsonTypeInfo(use = NAME, property = "type")</c> + <c>@JsonSubTypes</c> num sealed interface.
/// </summary>
/// <remarks>
/// <para>
/// Na escrita, o STJ põe o discriminador como PRIMEIRA propriedade. Na leitura, por padrão ele também EXIGE o
/// discriminador primeiro; <c>AllowOutOfOrderMetadataProperties = true</c> (.NET 9+) libera qualquer posição.
/// </para>
/// <para>
/// <b>PEGADINHA .NET 10:</b> um subtipo com uma propriedade chamada <c>Type</c> (que viraria <c>"type"</c>) conflita
/// com o discriminador, e o .NET 10 lança <see cref="InvalidOperationException"/> no primeiro uso (validação nova de
/// nomes de metadados). Por isso nenhum subtipo aqui tem <c>Type</c>. No Jackson, o equivalente é
/// <c>include = As.EXISTING_PROPERTY</c>.
/// </para>
/// </remarks>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "type")]
[JsonDerivedType(typeof(ExpressShipping), "express")]
[JsonDerivedType(typeof(PickupShipping), "pickup")]
public abstract record ShippingOption;

/// <summary>Entrega expressa: prazo em dias e frete.</summary>
public sealed record ExpressShipping(int Days, decimal Fee) : ShippingOption;

/// <summary>Retirada na loja.</summary>
public sealed record PickupShipping(string StoreCode) : ShippingOption;
