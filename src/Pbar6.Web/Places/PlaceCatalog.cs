using System.Collections.Concurrent;
using Microsoft.Extensions.DependencyInjection;
using Pbar6.Core.Problems;
using Pbar6.Scripting.Commands.Choosing;
using Pbar6.Scripting.Commands.Permitting;
using Pbar6.Scripting.Configuration;
using Pbar6.Scripting.Configuration.Loading;
using Pbar6.Scripting.DataSources;
using Pbar6.Scripting.Hosting;
using Pbar6.Sql.Access;
using Pbar6.Tool.Repository;
using Pbar6.Web.Hosting;

namespace Pbar6.Web.Places;

public sealed class PlaceCatalog(RepositoryFolder repository, WebSettings settings)
{
    private readonly ConcurrentDictionary<string, OpenPlace> openPlaces = [];

    public IReadOnlyList<PlaceView> ReadAll() => SettingsFiles.ListPlaces(repository.Path).Where(IsShown).OrderByDescending(place => place == SettingsFiles.CurrentPlace).Select(Describe).ToList();

    public bool IsProduction(string place) => Open(place).GetRequiredService<PlatformSettings>().IsProduction;

    public PlaceQuestions ListQuestions(string place, bool changesData, bool mayDelete, bool onlyOwnTables = false)
    {
        var settings = Open(place).GetRequiredService<PlatformSettings>();
        return new PlaceQuestions(PersonQuestion.List(place, changesData && settings.IsProduction, mayDelete), WhereDataChanges.Describe(settings, onlyOwnTables));
    }

    public void EnsureAnswered(string place, bool changesData, bool mayDelete, IReadOnlyList<string>? answers)
    {
        var questions = ListQuestions(place, changesData, mayDelete).Questions;
        if (questions.Count != (answers?.Count ?? 0) || questions.Zip(answers ?? []).Any(pair => !pair.First.IsAnsweredBy(pair.Second)))
            throw new UserDecisionNeededException($"This was not confirmed, so nothing was started. The questions are: {string.Join(". ", questions.Select(question => question.Text))}.");
    }

    public PlaceContents ReadContents(string place)
    {
        var services = Open(place);
        var settings = services.GetRequiredService<PlatformSettings>();
        var dataSources = services.GetRequiredService<DataSourceCatalog>();
        return new PlaceContents(
            settings.DataSources.Select(source => new NamedSource(source.Key, source.Value.Type, dataSources.Offers<SqlDatabase>(source.Key), source.Value.Load is not null)).ToList(),
            [.. settings.Indices.Keys], [.. settings.Topics.Keys], [.. settings.Datasets.Keys]);
    }

    public IServiceProvider Open(string place)
    {
        if (!IsShown(place)) throw new UserDecisionNeededException($"This UI does not show the place '{place}'.");
        var changedAt = FindLastChange(place);
        var open = openPlaces.GetOrAdd(place, _ => Connect(place, changedAt));
        if (open.ChangedAt != changedAt) open = openPlaces[place] = Connect(place, changedAt);
        return open.Services;
    }

    private bool IsShown(string place) => settings.Places.Count == 0 || settings.Places.Contains(place);

    private PlaceView Describe(string place)
    {
        try
        {
            return new PlaceView(place, SettingsFiles.LoadPlace(repository.Path, place).Settings.IsProduction, null);
        }
        catch (Exception problem) when (problem is UserDecisionNeededException or JsonException)
        {
            return new PlaceView(place, true, problem.Message);
        }
    }

    private OpenPlace Connect(string place, DateTime changedAt)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton(new CommandArguments([]));
        services.AddPlatform();
        services.AddSingleton(SettingsFiles.LoadPlace(repository.Path, place));
        services.AddTaskStorage();
        return new OpenPlace(services.BuildServiceProvider(), changedAt);
    }

    private DateTime FindLastChange(string place) => new[] { SettingsFiles.FindSharedFile(repository.Path), SettingsFiles.FindPlaceFile(repository.Path, place) }.Max(File.GetLastWriteTimeUtc);
}
