using Pbar6.Scripting.Commands.Choosing;
using Pbar6.Scripting.Commands.Output;
using Pbar6.Scripting.Configuration.Explaining;
using Pbar6.Scripting.Configuration.Loading;
using Pbar6.Tool.Repository;

namespace Pbar6.Tool.Commands.Data;

public sealed class SettingsCommand(RepositoryFolder repository, LoadedSettings loaded, CommandArguments arguments, ICommandOutput output) : INamedCommand
{
    private const string SchemaFile = "pbar6.schema.json";

    public static string Name => "settings";

    public static string Description => "Explains every setting and shows its value. Options: --file FILE writes the settings of --on PLACE into one file for OpenShift, --json shows them, --schema writes the help for editors";

    public Task<int> Execute(CancellationToken cancellation)
    {
        if (arguments.Has("schema")) WriteSchema();
        else if (arguments.Find("file") is { } file) WriteAllSettings(file);
        else if (arguments.Has("json")) output.Show(loaded.Json.ToJsonString(SettingsFiles.Format));
        else Explain();
        return Task.FromResult(ExitCode.Success);
    }

    private void WriteAllSettings(string file)
    {
        File.WriteAllText(file, loaded.Json.ToJsonString(SettingsFiles.Format) + "\n");
        output.Show($"Wrote {Path.GetFullPath(file)}");
    }

    private void WriteSchema()
    {
        var path = Path.Combine(repository.Path, SettingsFiles.Folder, SchemaFile);
        File.WriteAllText(path, SettingsSchema.Create().ToJsonString(SettingsFiles.Format) + "\n");
        output.Show($"Wrote {path}");
    }

    private void Explain()
    {
        foreach (var layer in loaded.Layers) output.Show($"from {layer.File}");
        foreach (var setting in SettingsCatalog.List())
        {
            output.Show($"{setting.Path}");
            output.Show($"    {setting.Description}");
            foreach (var (path, value) in FindValues(loaded.Json, setting.Path.Split('.'), "")) output.Show($"    {path} = {value}");
        }
    }

    private static IEnumerable<(string Path, string Value)> FindValues(JsonNode? node, IReadOnlyList<string> names, string path)
    {
        if (names.Count == 0) return node is null or JsonObject || node is JsonArray items && items.Any(item => item is JsonObject) ? [] : [(path, node.ToJsonString())];
        if (node is JsonArray list) return names[0] != SettingsCatalog.AnyNumber ? [] : list.ToList().SelectMany((item, position) => FindValues(item, names.Skip(1).ToList(), $"{path}.{position + 1}"));
        if (node is not JsonObject fields) return [];
        var chosen = names[0] == SettingsCatalog.AnyName ? fields.Select(field => field.Key) : fields.Select(field => field.Key).Where(name => string.Equals(name, names[0], StringComparison.OrdinalIgnoreCase));
        return chosen.ToList().SelectMany(name => FindValues(fields[name], names.Skip(1).ToList(), path.Length == 0 ? name : $"{path}.{name}"));
    }
}
