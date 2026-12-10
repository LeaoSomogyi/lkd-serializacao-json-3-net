namespace Lkd.SerializacaoJson.Api.Vendor;

/// <summary>
/// Fornecedor do produto — a classe "de terceiro" da peça 4.
/// </summary>
/// <remarks>
/// Finja que esta classe veio num .nupkg que você não pode alterar: por isso ela NÃO tem nenhum atributo de JSON.
/// O JSON dela (<c>{"name":...,"country":...}</c>, sem o <c>internalCode</c>) é decidido de fora, pelo
/// <c>Json/VendorInfoContract.cs</c>. Sem o modifier sairia <c>{"legalName":...,"country":...,"internalCode":...}</c>.
/// </remarks>
public sealed class VendorInfo
{
    public string LegalName { get; init; } = string.Empty;

    public string Country { get; init; } = string.Empty;

    public string InternalCode { get; init; } = string.Empty;
}
