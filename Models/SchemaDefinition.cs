using NoSqlSchemaEvolution.Enums;

namespace NoSqlSchemaEvolution.Models;

public class SchemaDefinition
{
    public string DatasetId { get; set; } = string.Empty;

    public int Version { get; set; } = 1;

    public SchemaSource Source { get; set; }

    public List<string> Fields { get; set; } = [];

    public Dictionary<string, DataType> Types { get; set; } = new();

    public Dictionary<string, FieldProperty> Properties { get; set; } = new();

    public Dictionary<string, int> FieldCounts { get; set; } = new();

    public int TotalSampleCount { get; set; }

    public SchemaDefinition Clone()
    {
        return new SchemaDefinition
        {
            DatasetId = DatasetId,
            Version = Version,
            Source = Source,
            Fields = [.. Fields],
            Types = new Dictionary<string, DataType>(Types),
            Properties = new Dictionary<string, FieldProperty>(Properties),
            FieldCounts = new Dictionary<string, int>(FieldCounts),
            TotalSampleCount = TotalSampleCount
        };
    }
}
