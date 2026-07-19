using MongoDB.Driver;
using NoSqlSchemaEvolution.Models;

namespace NoSqlSchemaEvolution.Data;

public class SchemaRepository
{
    private readonly IMongoCollection<SchemaDefinition> _schemas;
    private readonly IMongoCollection<SchemaDefinition> _history;

    public SchemaRepository(IMongoDatabase database)
    {
        _schemas = database.GetCollection<SchemaDefinition>("schemas");
        _history = database.GetCollection<SchemaDefinition>("schema_history");
    }

    public async Task<SchemaDefinition?> GetLatestAsync(string datasetId, CancellationToken cancellationToken = default)
    {
        return await _schemas
            .Find(schema => schema.DatasetId == datasetId)
            .SortByDescending(schema => schema.Version)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<List<SchemaDefinition>> GetHistoryAsync(
        string datasetId,
        CancellationToken cancellationToken = default)
    {
        return await _history
            .Find(schema => schema.DatasetId == datasetId)
            .SortByDescending(schema => schema.Version)
            .ToListAsync(cancellationToken);
    }

    public async Task SaveAsync(SchemaDefinition schema, CancellationToken cancellationToken = default)
    {
        var existing = await GetLatestAsync(schema.DatasetId, cancellationToken);
        if (existing is not null)
        {
            await _history.InsertOneAsync(existing, cancellationToken: cancellationToken);
            await _schemas.DeleteOneAsync(
                current => current.DatasetId == schema.DatasetId,
                cancellationToken);
        }

        await _schemas.InsertOneAsync(schema, cancellationToken: cancellationToken);
    }
}
