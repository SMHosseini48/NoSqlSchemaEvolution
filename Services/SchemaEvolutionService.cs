using System.Text.Json;
using NoSqlSchemaEvolution.Data;
using NoSqlSchemaEvolution.Enums;
using NoSqlSchemaEvolution.Models;

namespace NoSqlSchemaEvolution.Services;

public class SchemaEvolutionService : ISchemaEvolutionService
{
    private readonly SchemaRepository _schemaRepository;
    private readonly DatasetRepository _datasetRepository;
    private readonly MongoJsonSchemaSync _jsonSchemaSync;

    public SchemaEvolutionService(
        SchemaRepository schemaRepository,
        DatasetRepository datasetRepository,
        MongoJsonSchemaSync jsonSchemaSync)
    {
        _schemaRepository = schemaRepository;
        _datasetRepository = datasetRepository;
        _jsonSchemaSync = jsonSchemaSync;
    }

    public async Task<IngestionResult> ManageIngestionAsync(
        string datasetId,
        IngestionMode mode,
        JsonElement inputData,
        double theta,
        ManualSchemaInput? manualSchema,
        CancellationToken cancellationToken = default)
    {
        var existingSchema = await _schemaRepository.GetLatestAsync(datasetId, cancellationToken);

        if (existingSchema is null)
        {
            return mode switch
            {
                IngestionMode.ManualSchema => await CreateManualSchemaAsync(
                    datasetId, manualSchema, inputData, cancellationToken),
                IngestionMode.SampleInference => await CreateInferredSchemaAsync(
                    datasetId, inputData, cancellationToken),
                _ => Reject("Unsupported ingestion mode.")
            };
        }

        var batch = TypeInferenceHelper.AnalyzeBatch(inputData);
        var evolutionResult = HandleSchemaEvolution(existingSchema, batch, theta);
        if (!evolutionResult.Accepted)
        {
            return evolutionResult;
        }

        var schemaToPersist = evolutionResult.Schema!;
        await _schemaRepository.SaveAsync(schemaToPersist, cancellationToken);
        await _jsonSchemaSync.ApplyValidatorAsync(schemaToPersist, cancellationToken);
        await _datasetRepository.InsertBatchAsync(datasetId, batch.Records, cancellationToken);

        evolutionResult.RecordsProcessed = batch.BatchSize;
        return evolutionResult;
    }

    private async Task<IngestionResult> CreateManualSchemaAsync(
        string datasetId,
        ManualSchemaInput? manualSchema,
        JsonElement inputData,
        CancellationToken cancellationToken)
    {
        if (manualSchema is null)
        {
            return Reject("Manual schema definition is required for MANUAL_SCHEMA mode.");
        }

        var validationError = ValidateManualSchema(manualSchema);
        if (validationError is not null)
        {
            return Reject(validationError);
        }

        var batch = TypeInferenceHelper.AnalyzeBatch(inputData);
        var schema = new SchemaDefinition
        {
            DatasetId = datasetId,
            Version = 1,
            Source = SchemaSource.Manual,
            Fields = [.. manualSchema.Fields],
            Types = new Dictionary<string, DataType>(manualSchema.Types),
            Properties = new Dictionary<string, FieldProperty>(manualSchema.Properties),
            FieldCounts = new Dictionary<string, int>(),
            TotalSampleCount = batch.BatchSize
        };

        foreach (var field in schema.Fields)
        {
            schema.FieldCounts[field] = batch.FieldCounts.GetValueOrDefault(field, 0);
        }

        await _schemaRepository.SaveAsync(schema, cancellationToken);
        await _jsonSchemaSync.ApplyValidatorAsync(schema, cancellationToken);
        await _datasetRepository.InsertBatchAsync(datasetId, batch.Records, cancellationToken);

        return new IngestionResult
        {
            Accepted = true,
            SchemaEvolved = false,
            Schema = schema,
            RecordsProcessed = batch.BatchSize
        };
    }

    private async Task<IngestionResult> CreateInferredSchemaAsync(
        string datasetId,
        JsonElement inputData,
        CancellationToken cancellationToken)
    {
        var batch = TypeInferenceHelper.AnalyzeBatch(inputData);
        var schema = new SchemaDefinition
        {
            DatasetId = datasetId,
            Version = 1,
            Source = SchemaSource.Inferred,
            Fields = batch.Fields.OrderBy(field => field).ToList(),
            Types = new Dictionary<string, DataType>(batch.Types),
            Properties = batch.Fields.ToDictionary(field => field, _ => FieldProperty.Required),
            FieldCounts = new Dictionary<string, int>(batch.FieldCounts),
            TotalSampleCount = batch.BatchSize
        };

        await _schemaRepository.SaveAsync(schema, cancellationToken);
        await _jsonSchemaSync.ApplyValidatorAsync(schema, cancellationToken);
        await _datasetRepository.InsertBatchAsync(datasetId, batch.Records, cancellationToken);

        return new IngestionResult
        {
            Accepted = true,
            SchemaEvolved = false,
            Schema = schema,
            RecordsProcessed = batch.BatchSize
        };
    }

    internal static IngestionResult HandleSchemaEvolution(
        SchemaDefinition schema,
        BatchAnalysis batch,
        double theta)
    {
        if (IsPerfectMatch(schema, batch))
        {
            UpdateCounts(schema, batch);
            return new IngestionResult
            {
                Accepted = true,
                SchemaEvolved = false,
                Schema = schema
            };
        }

        return schema.Source switch
        {
            SchemaSource.Inferred => EvolveSchema(schema, batch, theta),
            SchemaSource.Manual => HandleRestrictedManualEvolution(schema, batch, theta),
            _ => Reject("Unsupported schema source.")
        };
    }

    internal static IngestionResult EvolveSchema(
        SchemaDefinition schema,
        BatchAnalysis batch,
        double theta)
    {
        var evolved = schema.Clone();
        evolved.Version++;
        var schemaEvolved = false;

        foreach (var field in schema.Fields.Where(field => !batch.Fields.Contains(field)))
        {
            var presenceRatio = CalculatePresenceRatio(schema, field, batch.BatchSize);
            if (presenceRatio < theta && evolved.Properties[field] == FieldProperty.Required)
            {
                evolved.Properties[field] = FieldProperty.Optional;
                schemaEvolved = true;
            }
        }

        foreach (var field in batch.Fields.Where(field => !schema.Fields.Contains(field)))
        {
            evolved.Fields.Add(field);
            evolved.Types[field] = batch.Types[field];
            evolved.Properties[field] = FieldProperty.Optional;
            evolved.FieldCounts[field] = batch.FieldCounts[field];
            schemaEvolved = true;
        }

        foreach (var field in batch.Fields.Intersect(schema.Fields))
        {
            if (schema.Types[field] == batch.Types[field])
            {
                continue;
            }

            var (success, resolvedType) = TypeConflictResolver.ResolveTypeConflict(
                schema.Types[field], batch.Types[field]);
            if (!success)
            {
                return Reject($"Type conflict for field '{field}': {schema.Types[field]} vs {batch.Types[field]}.");
            }

            if (resolvedType != schema.Types[field])
            {
                evolved.Types[field] = resolvedType;
                schemaEvolved = true;
            }
        }

        UpdateCounts(evolved, batch);

        return new IngestionResult
        {
            Accepted = true,
            SchemaEvolved = schemaEvolved || evolved.Version > schema.Version,
            Schema = evolved
        };
    }

    internal static IngestionResult HandleRestrictedManualEvolution(
        SchemaDefinition schema,
        BatchAnalysis batch,
        double theta)
    {
        var newFields = batch.Fields.Except(schema.Fields).ToList();
        if (newFields.Count > 0)
        {
            return Reject($"Manual schema does not allow new fields: {string.Join(", ", newFields)}.");
        }

        foreach (var field in batch.Fields.Intersect(schema.Fields))
        {
            if (schema.Types[field] == batch.Types[field])
            {
                continue;
            }

            var (success, _) = TypeConflictResolver.ResolveTypeConflict(schema.Types[field], batch.Types[field]);
            if (!success)
            {
                return Reject($"Type conflict for field '{field}': {schema.Types[field]} vs {batch.Types[field]}.");
            }

            return Reject($"Manual schema does not allow type changes for field '{field}'.");
        }

        var missingRequiredFields = schema.Fields
            .Where(field => schema.Properties[field] == FieldProperty.Required && !batch.Fields.Contains(field))
            .ToList();

        if (missingRequiredFields.Count == 0)
        {
            UpdateCounts(schema, batch);
            return new IngestionResult
            {
                Accepted = true,
                SchemaEvolved = false,
                Schema = schema
            };
        }

        var fieldsToDemote = new List<string>();
        foreach (var field in missingRequiredFields)
        {
            var presenceRatio = CalculatePresenceRatio(schema, field, batch.BatchSize);
            if (presenceRatio >= theta)
            {
                return Reject($"Required field '{field}' is missing and its presence ratio ({presenceRatio:F2}) is above theta ({theta:F2}).");
            }

            fieldsToDemote.Add(field);
        }

        var evolved = schema.Clone();
        evolved.Version++;
        foreach (var field in fieldsToDemote)
        {
            evolved.Properties[field] = FieldProperty.Optional;
        }

        UpdateCounts(evolved, batch);

        return new IngestionResult
        {
            Accepted = true,
            SchemaEvolved = true,
            Schema = evolved
        };
    }

    private static bool IsPerfectMatch(SchemaDefinition schema, BatchAnalysis batch)
    {
        if (!schema.Fields.ToHashSet().SetEquals(batch.Fields))
        {
            return false;
        }

        foreach (var field in schema.Fields)
        {
            if (schema.Types[field] != batch.Types[field])
            {
                return false;
            }
        }

        foreach (var field in schema.Fields.Where(field => schema.Properties[field] == FieldProperty.Required))
        {
            if (!batch.Fields.Contains(field))
            {
                return false;
            }

            if (batch.FieldCounts.GetValueOrDefault(field) != batch.BatchSize)
            {
                return false;
            }
        }

        return true;
    }

    private static void UpdateCounts(SchemaDefinition schema, BatchAnalysis batch)
    {
        foreach (var (field, count) in batch.FieldCounts)
        {
            schema.FieldCounts.TryGetValue(field, out var existingCount);
            schema.FieldCounts[field] = existingCount + count;
        }

        schema.TotalSampleCount += batch.BatchSize;
    }

    private static double CalculatePresenceRatio(SchemaDefinition schema, string field, int batchSize)
    {
        var fieldCount = schema.FieldCounts.GetValueOrDefault(field, 0);
        var denominator = schema.TotalSampleCount + batchSize;
        return denominator == 0 ? 0 : (double)fieldCount / denominator;
    }

    private static string? ValidateManualSchema(ManualSchemaInput manualSchema)
    {
        if (manualSchema.Fields.Count == 0)
        {
            return "Manual schema must define at least one field.";
        }

        if (manualSchema.Fields.Count != manualSchema.Fields.Distinct(StringComparer.Ordinal).Count())
        {
            return "Manual schema fields must be unique.";
        }

        foreach (var field in manualSchema.Fields)
        {
            if (!manualSchema.Types.ContainsKey(field))
            {
                return $"Manual schema is missing type for field '{field}'.";
            }

            if (!manualSchema.Properties.ContainsKey(field))
            {
                return $"Manual schema is missing property for field '{field}'.";
            }

            if (!Enum.IsDefined(manualSchema.Types[field]))
            {
                return $"Manual schema has invalid type for field '{field}'.";
            }

            if (!Enum.IsDefined(manualSchema.Properties[field]))
            {
                return $"Manual schema has invalid property for field '{field}'.";
            }
        }

        return null;
    }

    private static IngestionResult Reject(string reason) =>
        new()
        {
            Accepted = false,
            RejectionReason = reason
        };
}
