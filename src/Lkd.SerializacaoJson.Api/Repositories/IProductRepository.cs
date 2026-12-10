using Lkd.SerializacaoJson.Api.Domain;

namespace Lkd.SerializacaoJson.Api.Repositories;

/// <summary>
/// Abstração de persistência — uma interface DO DOMÍNIO (as mesmas operações do <c>ProductRepository</c> do
/// repo Java). Implementada pelo <see cref="MongoProductRepository"/> (nos testes, por um fake em memória).
/// </summary>
public interface IProductRepository
{
    Task<IReadOnlyList<Product>> GetAllAsync(CancellationToken cancellationToken = default);

    /// <summary>Retorna <c>null</c> se não existir OU se o id não for um ObjectId válido.</summary>
    Task<Product?> GetByIdAsync(string id, CancellationToken cancellationToken = default);

    Task<Product> AddAsync(Product product, CancellationToken cancellationToken = default);

    /// <summary>Substitui o documento inteiro. <c>false</c> se não encontrou.</summary>
    Task<bool> UpdateAsync(Product product, CancellationToken cancellationToken = default);

    /// <summary><c>false</c> se não encontrou.</summary>
    Task<bool> DeleteAsync(string id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Peça 5 — até <paramref name="limit"/> produtos, ordenados por <c>_id</c> ascendente, entregues UM A UM
    /// à medida que o cursor do banco anda. Quem consome com <c>await foreach</c> fecha o cursor no fim (ou se
    /// cancelar). No Java: <c>Stream&lt;Product&gt; stream(int limit)</c>, que quem chama precisa fechar.
    /// </summary>
    IAsyncEnumerable<Product> StreamAsync(int limit, CancellationToken cancellationToken = default);
}
