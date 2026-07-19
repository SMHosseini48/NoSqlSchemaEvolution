namespace NoSqlSchemaEvolution.Models;

public class IngestionResult
{
    public bool Accepted { get; set; }

    public string? RejectionReason { get; set; }

    public bool SchemaEvolved { get; set; }

    public SchemaDefinition? Schema { get; set; }

    public int RecordsProcessed { get; set; }
}
