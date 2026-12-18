using System.Reflection;
using Pbar6.Core.Problems;
using Pbar6.Sql.Tables.Mapping;

namespace Pbar6.Scripting.Assembling;

public static class TableMappingFactory
{
    private static readonly HashSet<Type> ColumnTypes = [typeof(string), typeof(long), typeof(double), typeof(decimal), typeof(bool), typeof(DateTime)];

    public static TableMapping Create(Type rowType, string table, PropertyInfo? idProperty)
    {
        var id = idProperty ?? FindIdByConvention(rowType);
        var columns = rowType.GetProperties().Where(ColumnNaming.IsColumn).Select(DescribeColumn).ToList();
        return new TableMapping(table, columns.Single(column => column.Name == ColumnNaming.FindName(id)), columns);
    }

    private static PropertyInfo FindIdByConvention(Type rowType) =>
        rowType.GetProperty("Id") ?? rowType.GetProperty($"{rowType.Name}Id")
        ?? throw new UserDecisionNeededException($"{rowType.Name} has no property Id or {rowType.Name}Id. Name the ID with .Id(row => row.SomeProperty).");

    private static ColumnMapping DescribeColumn(PropertyInfo property)
    {
        var type = SimplifyType(property.PropertyType);
        if (!ColumnTypes.Contains(type)) throw new UserDecisionNeededException($"{property.DeclaringType!.Name}.{property.Name} is not a simple column. Mark it with [NotMapped], or use a smaller record for this script.");
        return new ColumnMapping(ColumnNaming.FindName(property), type);
    }

    private static Type SimplifyType(Type type)
    {
        var actualType = Nullable.GetUnderlyingType(type) ?? type;
        return actualType == typeof(int) || actualType == typeof(short) ? typeof(long) : actualType;
    }
}
