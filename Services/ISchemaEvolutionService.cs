using System.Text.Json;
using NoSqlSchemaEvolution.Data;
using NoSqlSchemaEvolution.Enums;
using NoSqlSchemaEvolution.Models;

namespace NoSqlSchemaEvolution.Services;

public interface ISchemaEvolutionService
{
    Task<IngestionResult> ManageIngestionAsync(
        string datasetId,
        IngestionMode mode,
        JsonElement inputData,
        double theta,
        ManualSchemaInput? manualSchema,
        CancellationToken cancellationToken = default);
}
