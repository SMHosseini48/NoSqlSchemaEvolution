using System.Text.Json;
using NoSqlSchemaEvolution.Enums;

namespace NoSqlSchemaEvolution.Models;

public class IngestionRequest
{
    public IngestionMode Mode { get; set; }

    public JsonElement InputData { get; set; }

    public double Theta { get; set; } = 0.8;

    public ManualSchemaInput? ManualSchema { get; set; }
}

public class ManualSchemaInput
{
    public List<string> Fields { get; set; } = [];

    public Dictionary<string, DataType> Types { get; set; } = new();

    public Dictionary<string, FieldProperty> Properties { get; set; } = new();
}
