using System.Runtime.CompilerServices;
using Lkd.SerializacaoJson.Api.Domain;
using Lkd.SerializacaoJson.Api.Dtos;
using Lkd.SerializacaoJson.Api.Repositories;

namespace Lkd.SerializacaoJson.Api.Services;

/// <summary>Regras do catálogo. <b>Scoped</b> (convenção da série para services no .NET).</summary>
public sealed class ProductService(IProductRepository repository, TimeProvider timeProvider) : IProductService
{
    /// <summary>Padrão e limites do <c>?limit=</c> (summary e stream). Fora do intervalo: ajustado, sem erro.</summary>
    public const int DefaultLimit = 100;
    public const int MaxLimit = 1000;

    public static int ClampLimit(int? limit) => Math.Clamp(limit ?? DefaultLimit, 1, MaxLimit);

    public async Task<IReadOnlyList<ProductResponse>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        var products = await repository.GetAllAsync(cancellationToken);
        return products.Select(p => p.ToResponse()).ToList();
    }

    public async Task<IReadOnlyList<ProductResponse>> GetFirstAsync(int limit, CancellationToken cancellationToken = default)
    {
        var result = new List<ProductResponse>();
        await foreach (var product in repository.StreamAsync(limit, cancellationToken))
        {
            result.Add(product.ToResponse());
        }

        return result;
    }

    /// <summary>
    /// Iterador à mão (nada de <c>Select</c> assíncrono): mapeia cada produto à medida que o cursor entrega.
    /// </summary>
    public async IAsyncEnumerable<ProductResponse> StreamAsync(
        int limit,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        await foreach (var product in repository.StreamAsync(limit, cancellationToken))
        {
            yield return product.ToResponse();
        }
    }

    public async Task<ProductResponse> GetByIdAsync(string id, CancellationToken cancellationToken = default)
    {
        var product = await repository.GetByIdAsync(id, cancellationToken)
            ?? throw new ProductNotFoundException(id);

        return product.ToResponse();
    }

    public async Task<ProductResponse> CreateAsync(ProductRequest request, CancellationToken cancellationToken = default)
    {
        var product = new Product { CreatedAt = UtcNowMillis() };
        request.ApplyTo(product);

        var created = await repository.AddAsync(product, cancellationToken);
        return created.ToResponse();
    }

    public async Task<ProductResponse> UpdateAsync(string id, ProductRequest request, CancellationToken cancellationToken = default)
    {
        var product = await repository.GetByIdAsync(id, cancellationToken)
            ?? throw new ProductNotFoundException(id);

        // PUT = substituição dos campos editáveis; createdAt é preservado.
        request.ApplyTo(product);

        if (!await repository.UpdateAsync(product, cancellationToken))
        {
            throw new ProductNotFoundException(id);
        }

        return product.ToResponse();
    }

    public async Task DeleteAsync(string id, CancellationToken cancellationToken = default)
    {
        if (!await repository.DeleteAsync(id, cancellationToken))
        {
            throw new ProductNotFoundException(id);
        }
    }

    /// <summary>
    /// O BSON date do Mongo guarda MILISSEGUNDOS. Truncamos aqui para que a resposta do POST
    /// seja idêntica à de um GET posterior (sem os 7 dígitos de ticks do .NET).
    /// </summary>
    private DateTime UtcNowMillis()
    {
        var now = timeProvider.GetUtcNow().UtcDateTime;
        return now.AddTicks(-(now.Ticks % TimeSpan.TicksPerMillisecond));
    }
}
