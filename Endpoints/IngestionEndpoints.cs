using NoSqlSchemaEvolution.Data;
using NoSqlSchemaEvolution.Models;
using NoSqlSchemaEvolution.Services;

namespace NoSqlSchemaEvolution.Endpoints;

public static class IngestionEndpoints
{
    public static RouteGroupBuilder MapIngestionEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/datasets/{datasetId}")
            .WithTags("Schema Evolution");

        group.MapPost("/ingest", IngestAsync)
            .WithName("IngestDataset")
            .WithOpenApi();

        group.MapGet("/schema", GetSchemaAsync)
            .WithName("GetDatasetSchema")
            .WithOpenApi();

        group.MapGet("/schema/history", GetSchemaHistoryAsync)
            .WithName("GetDatasetSchemaHistory")
            .WithOpenApi();

        return group;
    }

    private static async Task<IResult> IngestAsync(
        string datasetId,
        IngestionRequest request,
        ISchemaEvolutionService schemaEvolutionService,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(datasetId))
        {
            return Results.BadRequest(new { error = "Dataset id is required." });
        }

        try
        {
            var result = await schemaEvolutionService.ManageIngestionAsync(
                datasetId,
                request.Mode,
                request.InputData,
                request.Theta,
                request.ManualSchema,
                cancellationToken);

            return result.Accepted
                ? Results.Ok(result)
                : Results.BadRequest(result);
        }
        catch (ArgumentException ex)
        {
            return Results.BadRequest(new IngestionResult
            {
                Accepted = false,
                RejectionReason = ex.Message
            });
        }
        catch (InvalidOperationException ex)
        {
            return Results.BadRequest(new IngestionResult
            {
                Accepted = false,
                RejectionReason = ex.Message
            });
        }
    }

    private static async Task<IResult> GetSchemaAsync(
        string datasetId,
        SchemaRepository schemaRepository,
        CancellationToken cancellationToken)
    {
        var schema = await schemaRepository.GetLatestAsync(datasetId, cancellationToken);
        return schema is null ? Results.NotFound() : Results.Ok(schema);
    }

    private static async Task<IResult> GetSchemaHistoryAsync(
        string datasetId,
        SchemaRepository schemaRepository,
        CancellationToken cancellationToken)
    {
        var history = await schemaRepository.GetHistoryAsync(datasetId, cancellationToken);
        return Results.Ok(history);
    }
}
