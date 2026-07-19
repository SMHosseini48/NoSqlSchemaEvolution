using NoSqlSchemaEvolution.Enums;

namespace NoSqlSchemaEvolution.Models;

public class BatchAnalysis
{
    public int BatchSize { get; set; }

    public HashSet<string> Fields { get; set; } = [];

    public Dictionary<string, DataType> Types { get; set; } = new();

    public Dictionary<string, int> FieldCounts { get; set; } = new();

    public List<Dictionary<string, object?>> Records { get; set; } = [];
}
