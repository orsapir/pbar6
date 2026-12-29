using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using Pbar6.Core.Problems;

namespace Pbar6.Scripting.Configuration.Loading;

public static class SettingsFiles
{
    public const string CompleteFileVariable = "PBAR6_CONFIG";
    public const string PlaceVariable = "PBAR6_PLACE";
    public const string Folder = "config";
    public const string DefaultPlace = "laptop";

    private const string SharedFile = "shared.json";
    private const string PlacesFolder = "places";
    private const string SchemaReference = "$schema";
    private const string ProductionSetting = "isProduction";

    public static readonly JsonSerializerOptions Format = new(JsonSerializerDefaults.Web) { UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow, WriteIndented = true, TypeInfoResolver = new DefaultJsonTypeInfoResolver() };

    private static readonly JsonDocumentOptions Reading = new() { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };

    public static string CurrentPlace => Environment.GetEnvironmentVariable(PlaceVariable) ?? DefaultPlace;

    public static LoadedSettings Load()
    {
        if (Environment.GetEnvironmentVariable(CompleteFileVariable) is { } completeFile) return Load([completeFile]);
        var root = FindRoot() ?? throw new UserDecisionNeededException($"There is no folder '{Folder}' with {SharedFile} here or above, and {CompleteFileVariable} is not set.");
        return LoadPlace(root, CurrentPlace);
    }

    public static LoadedSettings LoadPlace(string root, string place)
    {
        var loaded = LoadAlone(root, place);
        PlacesApart.EnsureNothingShared(root, place, loaded.Settings);
        return loaded;
    }

    public static LoadedSettings LoadAlone(string root, string place) => Load(FindPlaceFiles(root, place));

    private static LoadedSettings Load(IReadOnlyList<string> files)
    {
        var json = files.Select(file => new SettingsLayer(file, Read(file))).ToList();
        var merged = json.Aggregate(new JsonObject(), (whole, layer) => JsonMerge.Merge(whole, layer.Json));
        var origin = string.Join(" and ", files);
        if (!json[^1].Json.Any(setting => setting.Key.Equals(ProductionSetting, StringComparison.OrdinalIgnoreCase)))
            throw new UserDecisionNeededException($"{files[^1]} does not say if this place is production. Write \"{ProductionSetting}\": true into it. Write false only for a place where a mistake does no harm.");
        try
        {
            var settings = merged.Deserialize<PlatformSettings>(Format)!;
            SettingsValidator.EnsureConsistent(settings);
            return new LoadedSettings(settings, merged, json);
        }
        catch (JsonException problem)
        {
            throw new UserDecisionNeededException($"The settings in {origin} are not right. {problem.Message}\n'pbar settings' shows every setting and what it does.");
        }
    }

    public static string FindSharedFile(string root) => Path.Combine(root, Folder, SharedFile);

    public static string FindPlaceFile(string root, string place) => Path.Combine(root, Folder, PlacesFolder, place + ".json");

    public static IReadOnlyList<string> ListPlaces(string root) => Directory.GetFiles(Path.Combine(root, Folder, PlacesFolder), "*.json").Select(file => Path.GetFileNameWithoutExtension(file)!).Order(StringComparer.Ordinal).ToList();

    private static IReadOnlyList<string> FindPlaceFiles(string root, string place)
    {
        if (!ListPlaces(root).Contains(place)) throw new UserDecisionNeededException($"There are no settings for the place '{place}'. There are: {string.Join(", ", ListPlaces(root))}.");
        return [Path.Combine(root, Folder, SharedFile), FindPlaceFile(root, place)];
    }

    public static string? FindRoot()
    {
        for (var folder = new DirectoryInfo(Environment.CurrentDirectory); folder is not null; folder = folder.Parent)
            if (File.Exists(Path.Combine(folder.FullName, Folder, SharedFile))) return folder.FullName;
        return null;
    }

    private static JsonObject Read(string file)
    {
        var json = (JsonObject)JsonNode.Parse(File.ReadAllText(file), documentOptions: Reading)!;
        json.Remove(SchemaReference);
        return json;
    }
}
