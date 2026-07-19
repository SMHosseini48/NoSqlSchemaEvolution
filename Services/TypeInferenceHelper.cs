using System.Globalization;
using System.Text.Json;
using NoSqlSchemaEvolution.Enums;
using NoSqlSchemaEvolution.Models;

namespace NoSqlSchemaEvolution.Services;

public static class TypeInferenceHelper
{
    public static BatchAnalysis AnalyzeBatch(JsonElement inputData)
    {
        if (inputData.ValueKind != JsonValueKind.Array)
        {
            throw new ArgumentException("Input data must be a JSON array of objects.");
        }

        var analysis = new BatchAnalysis();
        var records = inputData.EnumerateArray().ToList();
        analysis.BatchSize = records.Count;

        foreach (var record in records)
        {
            if (record.ValueKind != JsonValueKind.Object)
            {
                throw new ArgumentException("Each item in input data must be a JSON object.");
            }

            var parsedRecord = new Dictionary<string, object?>();

            foreach (var property in record.EnumerateObject())
            {
                if (property.Value.ValueKind is JsonValueKind.Object or JsonValueKind.Array)
                {
                    throw new ArgumentException($"Field '{property.Name}' must be a flat scalar value.");
                }

                analysis.Fields.Add(property.Name);
                var inferredType = InferType(property.Value);

                if (analysis.Types.TryGetValue(property.Name, out var existingType))
                {
                    var (success, resolvedType) = TypeConflictResolver.ResolveTypeConflict(existingType, inferredType);
                    if (!success)
                    {
                        throw new InvalidOperationException(
                            $"Type conflict within batch for field '{property.Name}': {existingType} vs {inferredType}.");
                    }

                    analysis.Types[property.Name] = resolvedType;
                }
                else
                {
                    analysis.Types[property.Name] = inferredType;
                }

                analysis.FieldCounts.TryGetValue(property.Name, out var count);
                analysis.FieldCounts[property.Name] = count + 1;
                parsedRecord[property.Name] = ConvertValue(property.Value);
            }

            analysis.Records.Add(parsedRecord);
        }

        return analysis;
    }

    public static DataType InferType(JsonElement value) =>
        value.ValueKind switch
        {
            JsonValueKind.True or JsonValueKind.False => DataType.Boolean,
            JsonValueKind.Number when value.TryGetInt64(out _) => DataType.Integer,
            JsonValueKind.Number => DataType.Float,
            JsonValueKind.String when IsDateString(value.GetString()) => DataType.Date,
            JsonValueKind.String => DataType.String,
            JsonValueKind.Null => DataType.String,
            _ => DataType.String
        };

    private static bool IsDateString(string? value) =>
        !string.IsNullOrWhiteSpace(value) &&
        DateTime.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out _);

    private static object? ConvertValue(JsonElement value) =>
        value.ValueKind switch
        {
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            JsonValueKind.Number when value.TryGetInt64(out var longValue) => longValue,
            JsonValueKind.Number when value.TryGetDouble(out var doubleValue) => doubleValue,
            JsonValueKind.String => value.GetString(),
            JsonValueKind.Null => null,
            _ => value.GetRawText()
        };
}
