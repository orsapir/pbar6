using System.Reflection;
using Pbar6.Core.Problems;

namespace Pbar6.Scripting.Computation;

public static class FieldNaming
{
    public static string FindName(this JsonSerializerOptions format, PropertyInfo property) =>
        format.GetTypeInfo(property.DeclaringType!).Properties.FirstOrDefault(field => field.AttributeProvider is PropertyInfo candidate && candidate.Name == property.Name)?.Name
        ?? throw new UserDecisionNeededException($"{property.DeclaringType!.Name}.{property.Name} is marked as not stored, so a script can't use it as a field.");
}
