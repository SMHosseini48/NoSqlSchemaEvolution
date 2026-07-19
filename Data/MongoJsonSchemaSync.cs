using MongoDB.Bson;
using MongoDB.Driver;
using NoSqlSchemaEvolution.Enums;
using NoSqlSchemaEvolution.Models;

namespace NoSqlSchemaEvolution.Data;

public class MongoJsonSchemaSync
{
    private readonly IMongoDatabase _database;

    public MongoJsonSchemaSync(IMongoDatabase database)
    {
        _database = database;
    }

    public async Task ApplyValidatorAsync(SchemaDefinition schema, CancellationToken cancellationToken = default)
    {
        var collectionName = GetCollectionName(schema.DatasetId);
        var validator = BuildValidator(schema);

        var collectionNamesCursor = await _database.ListCollectionNamesAsync(cancellationToken: cancellationToken);
        var collectionNames = await collectionNamesCursor.ToListAsync(cancellationToken);
        var exists = collectionNames.Contains(collectionName);

        if (!exists)
        {
            var options = new CreateCollectionOptions<BsonDocument>
            {
                Validator = new BsonDocumentFilterDefinition<BsonDocument>(validator),
                ValidationLevel = DocumentValidationLevel.Moderate
            };
            await _database.CreateCollectionAsync(collectionName, options, cancellationToken);
            return;
        }

        var command = new BsonDocument
        {
            { "collMod", collectionName },
            { "validator", validator },
            { "validationLevel", "moderate" }
        };

        await _database.RunCommandAsync<BsonDocument>(command, cancellationToken: cancellationToken);
    }

    internal static BsonDocument BuildValidator(SchemaDefinition schema)
    {
        var properties = new BsonDocument();
        foreach (var field in schema.Fields)
        {
            properties.Add(field, new BsonDocument("bsonType", MapType(schema.Types[field])));
        }

        var requiredFields = schema.Fields
            .Where(field => schema.Properties[field] == FieldProperty.Required)
            .ToList();

        var jsonSchema = new BsonDocument
        {
            { "bsonType", "object" },
            { "properties", properties }
        };

        if (requiredFields.Count > 0)
        {
            jsonSchema.Add("required", new BsonArray(requiredFields));
        }

        return new BsonDocument("$jsonSchema", jsonSchema);
    }

    private static string MapType(DataType dataType) =>
        dataType switch
        {
            DataType.Integer => "long",
            DataType.Float => "double",
            DataType.String => "string",
            DataType.Boolean => "bool",
            DataType.Date => "date",
            _ => "string"
        };

    private static string GetCollectionName(string datasetId) => $"dataset_{datasetId}";
}
