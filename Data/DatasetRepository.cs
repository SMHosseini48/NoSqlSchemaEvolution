using MongoDB.Bson;
using MongoDB.Driver;

namespace NoSqlSchemaEvolution.Data;

public class DatasetRepository
{
    private readonly IMongoDatabase _database;

    public DatasetRepository(IMongoDatabase database)
    {
        _database = database;
    }

    public async Task InsertBatchAsync(
        string datasetId,
        IReadOnlyList<Dictionary<string, object?>> records,
        CancellationToken cancellationToken = default)
    {
        if (records.Count == 0)
        {
            return;
        }

        var collection = _database.GetCollection<BsonDocument>(GetCollectionName(datasetId));
        var documents = records.Select(ToBsonDocument).ToList();
        await collection.InsertManyAsync(documents, cancellationToken: cancellationToken);
    }

    private static BsonDocument ToBsonDocument(Dictionary<string, object?> record)
    {
        var document = new BsonDocument();
        foreach (var (key, value) in record)
        {
            document[key] = ToBsonValue(value);
        }

        return document;
    }

    private static BsonValue ToBsonValue(object? value) =>
        value switch
        {
            null => BsonNull.Value,
            bool boolValue => boolValue,
            int intValue => intValue,
            long longValue => longValue,
            double doubleValue => doubleValue,
            float floatValue => floatValue,
            DateTime dateTimeValue => dateTimeValue,
            string stringValue => stringValue,
            _ => BsonValue.Create(value)
        };

    private static string GetCollectionName(string datasetId) => $"dataset_{datasetId}";
}
