using System.Reflection;
using Pbar6.Core.Databases.Fields;

namespace Pbar6.Scripting.Computation;

public static class RowFields
{
    public static IReadOnlyList<UsedField> ListFields(this JsonSerializerOptions format, Type rowType) => format.GetTypeInfo(rowType).Properties
        .Where(field => field.AttributeProvider is PropertyInfo { CanWrite: true })
        .Select(field => Describe(field.Name, (PropertyInfo)field.AttributeProvider!))
        .ToList();

    public static UsedField Describe(string name, PropertyInfo property) => new(name, property.PropertyType, new NullabilityInfoContext().Create(property).ReadState == NullabilityState.Nullable);
}
