using System.Runtime.CompilerServices;
using Lkd.SerializacaoJson.Api.Domain;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Lkd.SerializacaoJson.Api.Repositories;

/// <summary>
/// Implementação com o driver oficial <c>MongoDB.Driver</c>. Scoped; o <see cref="IMongoClient"/>/
/// <see cref="IMongoDatabase"/> são singleton (pool de conexões, thread-safe).
/// </summary>
public sealed class MongoProductRepository : IProductRepository
{
    public const string CollectionName = "products";

    private readonly IMongoCollection<Product> _collection;

    public MongoProductRepository(IMongoDatabase database)
    {
        _collection = database.GetCollection<Product>(CollectionName);
    }

    public async Task<IReadOnlyList<Product>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        var products = await _collection
            .Find(Builders<Product>.Filter.Empty)
            .ToListAsync(cancellationToken);

        return products;
    }

    public async Task<Product?> GetByIdAsync(string id, CancellationToken cancellationToken = default)
    {
        // Id que não é ObjectId => tratamos como "não encontrado" (404), igual ao repo Java.
        if (!ObjectId.TryParse(id, out _))
        {
            return null;
        }

        return await _collection
            .Find(Builders<Product>.Filter.Eq(p => p.Id, id))
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<Product> AddAsync(Product product, CancellationToken cancellationToken = default)
    {
        // Gera o ObjectId no cliente (explícito, sem depender de convenção do driver).
        product.Id ??= ObjectId.GenerateNewId().ToString();

        await _collection.InsertOneAsync(product, cancellationToken: cancellationToken);
        return product;
    }

    public async Task<bool> UpdateAsync(Product product, CancellationToken cancellationToken = default)
    {
        if (product.Id is null || !ObjectId.TryParse(product.Id, out _))
        {
            return false;
        }

        var result = await _collection.ReplaceOneAsync(
            Builders<Product>.Filter.Eq(p => p.Id, product.Id),
            product,
            cancellationToken: cancellationToken);

        return result.MatchedCount > 0;
    }

    public async Task<bool> DeleteAsync(string id, CancellationToken cancellationToken = default)
    {
        if (!ObjectId.TryParse(id, out _))
        {
            return false;
        }

        var result = await _collection.DeleteOneAsync(
            Builders<Product>.Filter.Eq(p => p.Id, id),
            cancellationToken);

        return result.DeletedCount > 0;
    }

    /// <summary>
    /// Peça 5 — iterador escrito À MÃO sobre o cursor do driver (lição do post #1: evita a ambiguidade entre o
    /// <c>System.Linq.AsyncEnumerable</c> do .NET 10 e as extensões do driver).
    /// </summary>
    /// <remarks>
    /// O <c>using var cursor</c> fecha o cursor no servidor quando o <c>await foreach</c> de quem consome termina,
    /// é interrompido por exceção ou é cancelado (o <c>DisposeAsync</c> do iterador executa o <c>using</c>).
    /// <see cref="EnumeratorCancellationAttribute"/> liga o token do <c>WithCancellation</c> ao parâmetro.
    /// </remarks>
    public async IAsyncEnumerable<Product> StreamAsync(
        int limit,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        using var cursor = await _collection
            .Find(FilterDefinition<Product>.Empty)
            .SortBy(p => p.Id)
            .Limit(limit)
            .ToCursorAsync(cancellationToken);

        while (await cursor.MoveNextAsync(cancellationToken))
        {
            foreach (var product in cursor.Current)
            {
                yield return product;
            }
        }
    }
}
