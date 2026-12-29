using Pbar6.Core.Problems;
using Pbar6.Web.Scripts.Requests;

namespace Pbar6.Web.Hosting;

public sealed record WebSettings(int Port, bool IsDeployed, IReadOnlyList<string> Places, bool MayChangeProduction, bool HelpsRuns, bool ShowsPages, int MostJobsAtOnce, GitLabSettings? GitLab = null, string? OnlyScript = null)
{
    private const int LocalPort = 5170;
    private const int DefaultJobsAtOnce = 4;

    public static WebSettings Read(Func<string, string?> find, bool isDeployed) => new(
        ReadNumber(find, "PBAR6_UI_PORT") ?? LocalPort,
        isDeployed,
        (find("PBAR6_UI_PLACES") ?? "").Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries),
        !isDeployed || find("PBAR6_UI_PRODUCTION_CHANGES") == "true",
        find("PBAR6_UI_HELPS_RUNS") == "true",
        find("PBAR6_UI_SHOWS_PAGES") != "false",
        ReadNumber(find, "PBAR6_UI_MOST_JOBS") ?? DefaultJobsAtOnce,
        GitLabSettings.Read(find),
        find("PBAR6_UI_ONLY_SCRIPT"));

    private static int? ReadNumber(Func<string, string?> find, string name) => find(name) switch
    {
        null or "" => null,
        var text when int.TryParse(text, out var number) && number > 0 => number,
        var text => throw new UserDecisionNeededException($"{name} needs a number above 0, but it is '{text}'."),
    };
}
