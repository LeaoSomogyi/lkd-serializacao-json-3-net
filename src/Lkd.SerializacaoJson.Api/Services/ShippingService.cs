using System.Diagnostics;
using System.Globalization;
using Lkd.SerializacaoJson.Api.Dtos;
using Lkd.SerializacaoJson.Api.Shipping;

namespace Lkd.SerializacaoJson.Api.Services;

/// <summary>Peça 2 — cotação a partir de um <see cref="ShippingOption"/> já desserializado (polimórfico).</summary>
public sealed class ShippingService
{
    public QuoteResponse Quote(ShippingOption option) => new(option, Summarize(option));

    /// <summary>
    /// <c>switch</c> por tipo (no Java: pattern matching no sealed interface). O frete sai com 2 casas e ponto:
    /// <c>"0.00"</c> com <see cref="CultureInfo.InvariantCulture"/> arredonda "away from zero", o mesmo resultado
    /// do <c>setScale(2, HALF_UP)</c> do Java.
    /// </summary>
    public static string Summarize(ShippingOption option) => option switch
    {
        ExpressShipping express =>
            $"express: {express.Days.ToString(CultureInfo.InvariantCulture)} dia(s), frete {express.Fee.ToString("0.00", CultureInfo.InvariantCulture)}",
        PickupShipping pickup => $"pickup: loja {pickup.StoreCode}",
        _ => throw new UnreachableException($"Tipo de frete sem cotação: {option.GetType().Name}"),
    };
}
