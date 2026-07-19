using NoSqlSchemaEvolution.Enums;

namespace NoSqlSchemaEvolution.Services;

public static class TypeConflictResolver
{
    public static (bool Success, DataType ResolvedType) ResolveTypeConflict(DataType existing, DataType incoming)
    {
        if (existing == incoming)
        {
            return (true, existing);
        }

        if (existing == DataType.String || incoming == DataType.String)
        {
            return (true, DataType.String);
        }

        if (IsNumeric(existing) && IsNumeric(incoming))
        {
            return (true, DataType.Float);
        }

        if (existing == DataType.Date && incoming == DataType.String)
        {
            return (true, DataType.Date);
        }

        if (existing == DataType.String && incoming == DataType.Date)
        {
            return (true, DataType.Date);
        }

        if (existing == DataType.Boolean || incoming == DataType.Boolean)
        {
            return (false, DataType.String);
        }

        if (existing == DataType.Date || incoming == DataType.Date)
        {
            return (false, DataType.String);
        }

        return (false, DataType.String);
    }

    private static bool IsNumeric(DataType type) =>
        type is DataType.Integer or DataType.Float;
}
