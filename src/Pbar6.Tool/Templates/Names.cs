using System.Globalization;

namespace Pbar6.Tool.Templates;

public static class Names
{
    public static string ToPascalCase(string name) =>
        string.Concat(name.Split('_', '-', '/').Where(word => word.Length > 0).Select(word => CultureInfo.InvariantCulture.TextInfo.ToTitleCase(word.ToLowerInvariant())));

    public static string ToRowName(string table) => ToPascalCase(table).TrimEnd('s');

    public static string ToVariable(string typeName) => char.ToLowerInvariant(typeName[0]) + typeName[1..];
}
