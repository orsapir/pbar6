using Pbar6.Core.Problems;
using Pbar6.Scripting.Commands.Permitting;

namespace Pbar6.Scripting.Configuration.Loading;

public static class PlacesApart
{
    private const string Elasticsearch = "elasticsearch";
    private const string Kafka = "kafka";

    private static readonly string[] TypesThatMayBeShared = ["api", "files", "sqlite"];

    public static void EnsureNothingShared(string root, string place, PlatformSettings settings)
    {
        if (CommandStarter.IsInPod) return;
        foreach (var name in SettingsFiles.ListPlaces(root).Where(name => name != place))
        {
            if (TryLoad(root, name) is not { } other || other.IsProduction == settings.IsProduction) continue;
            var (here, there) = (new Place(place, settings), new Place(name, other));
            EnsureApart(production: settings.IsProduction ? here : there, trial: settings.IsProduction ? there : here);
        }
    }

    private static void EnsureApart(Place production, Place trial)
    {
        var shared = (
            from data in ListData(trial.Settings)
            where !data.IsReadOnly
            from real in ListData(production.Settings)
            where real.Address == data.Address && (!real.IsReadOnly || real.Name == data.Name)
            select (data.Name, data.Source, NameInProduction: real.Name, data.Address)).FirstOrDefault();
        if (shared.Name is null) return;
        throw new UserDecisionNeededException($"""
            '{trial.Name}' is not production, but it would change data of '{production.Name}', which is production:
              {shared.Name} in {trial.Name} and {shared.NameInProduction} in {production.Name} are the same: {shared.Address}
            Give each place a login file of its own, such as /secrets/{trial.Name}-{shared.Source}/connection and /secrets/{production.Name}-{shared.Source}/connection.
            {(shared.Source == trial.Settings.TaskStorage ? "The tables of pbar6 need a database user of their own in each place." : $"When '{trial.Name}' only reads there, such as to compare, write \"readOnly\": true for {shared.Source} in its file.")}
            """);
    }

    private static IEnumerable<PlaceData> ListData(PlatformSettings settings)
    {
        foreach (var (name, source) in settings.DataSources.Where(source => !TypesThatMayBeShared.Contains(source.Value.Type)))
        {
            if (ServerAddress.TryRead(source) is not { } address || ServerAddress.IsOnThisComputer(address)) continue;
            var names = source.Type switch
            {
                Elasticsearch => settings.Indices.Where(index => index.Value.DataSource == name).Select(index => (index.Key, $"{address} {index.Value.ReadAlias}")),
                Kafka => settings.Topics.Where(topic => topic.Value.DataSource == name).SelectMany(topic => address.Split(',', StringSplitOptions.TrimEntries).Select(server => (topic.Key, $"{server} {topic.Value.Topic}"))),
                _ => [(name, address)],
            };
            foreach (var (dataName, dataAddress) in names) yield return new(dataName, name, source.ReadOnly, dataAddress);
        }
    }

    private static PlatformSettings? TryLoad(string root, string place)
    {
        try
        {
            return SettingsFiles.LoadAlone(root, place).Settings;
        }
        catch (Exception problem) when (problem is UserDecisionNeededException or IOException or JsonException)
        {
            return null;
        }
    }

    private sealed record Place(string Name, PlatformSettings Settings);

    private sealed record PlaceData(string Name, string Source, bool IsReadOnly, string Address);
}
