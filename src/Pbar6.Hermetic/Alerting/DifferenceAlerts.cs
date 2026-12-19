using Microsoft.Extensions.Logging;
using Pbar6.Hermetic.Checking;
using Pbar6.Hermetic.Storage;

namespace Pbar6.Hermetic.Alerting;

public sealed class DifferenceAlerts(IReportedDifferences reported, ILogger<DifferenceAlerts> logger)
{
    private const int GrowthWorthAnAlert = 2;

    public async Task Report(CheckSummary summary, CancellationToken cancellation)
    {
        var before = await reported.Read(summary.Chain, cancellation);
        var now = new Dictionary<string, long>();
        foreach (var group in summary.OpenGroups)
        {
            var isKnown = before.TryGetValue(group.Id, out var lastReported);
            var needsAlert = !isKnown || group.Records >= lastReported * GrowthWorthAnAlert;
            if (needsAlert) Warn(summary.Chain, isKnown ? "GROWN" : "NEW", group);
            now[group.Id] = needsAlert ? group.Records : lastReported;
        }
        foreach (var id in before.Keys.Where(id => !now.ContainsKey(id))) logger.LogInformation("DIFFERENCE {Change} in {Chain}: group {Group} is not open any more", "GONE", summary.Chain, id);
        if (!IsSame(before, now)) await reported.Save(summary.Chain, now, cancellation);
    }

    public void ReportFailure(string chain, Exception problem) => logger.LogError("DIFFERENCE {Change} in {Chain}: nothing was compared. {Problem}", "NOT CHECKED", chain, problem.Message);

    private void Warn(string chain, string change, DifferenceGroup group) => logger.LogWarning(
        "DIFFERENCE {Change} in {Chain}, {Step}: {Field}, {Pattern}, {Records:N0} records since {Since:u}. Group {Group}, for example record {ExampleId}",
        change, chain, group.Step, group.Field, group.Pattern, group.Records, group.Since, group.Id, group.ExampleId);

    private static bool IsSame(IReadOnlyDictionary<string, long> before, IReadOnlyDictionary<string, long> now) => before.Count == now.Count && now.All(group => before.TryGetValue(group.Key, out var records) && records == group.Value);
}
