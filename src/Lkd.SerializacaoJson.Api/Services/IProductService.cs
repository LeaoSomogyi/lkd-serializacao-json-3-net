using Lkd.SerializacaoJson.Api.Dtos;

namespace Lkd.SerializacaoJson.Api.Services;

/// <summary>
/// Regras de negócio do catálogo. Quando o produto não existe, lança
/// <see cref="Domain.ProductNotFoundException"/> (vira 404 no <c>GlobalExceptionHandler</c>).
/// </summary>
public interface IProductService
{
    Task<IReadOnlyList<ProductResponse>> GetAllAsync(CancellationToken cancellationToken = default);

    /// <summary>Peça 4: os primeiros <paramref name="limit"/> produtos (por <c>_id</c>), numa lista.</summary>
    Task<IReadOnlyList<ProductResponse>> GetFirstAsync(int limit, CancellationToken cancellationToken = default);

    /// <summary>Peça 5: os primeiros <paramref name="limit"/> produtos (por <c>_id</c>), um a um.</summary>
    IAsyncEnumerable<ProductResponse> StreamAsync(int limit, CancellationToken cancellationToken = default);

    Task<ProductResponse> GetByIdAsync(string id, CancellationToken cancellationToken = default);

    Task<ProductResponse> CreateAsync(ProductRequest request, CancellationToken cancellationToken = default);

    Task<ProductResponse> UpdateAsync(string id, ProductRequest request, CancellationToken cancellationToken = default);

    Task DeleteAsync(string id, CancellationToken cancellationToken = default);
}
