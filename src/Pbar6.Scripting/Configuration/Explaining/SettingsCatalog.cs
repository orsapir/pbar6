using System.ComponentModel;
using System.Reflection;

namespace Pbar6.Scripting.Configuration.Explaining;

public static class SettingsCatalog
{
    private const string AnyName = "NAME";

    public static IReadOnlyList<SettingDescription> List() => Describe(typeof(PlatformSettings), "").ToList();

    private static IEnumerable<SettingDescription> Describe(Type type, string prefix)
    {
        foreach (var property in type.GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            if (property.GetCustomAttribute<DescriptionAttribute>()?.Description is not { } description) continue;
            var path = prefix + JsonNamingPolicy.CamelCase.ConvertName(property.Name);
            yield return new SettingDescription(path, description);
            var (innerType, innerPrefix) = property.PropertyType.IsGenericType && property.PropertyType.GetGenericArguments() is [_, var valueType] ? (valueType, $"{path}.{AnyName}.") : (property.PropertyType, $"{path}.");
            if (innerType.Assembly == type.Assembly)
                foreach (var inner in Describe(innerType, innerPrefix)) yield return inner;
        }
    }
}
