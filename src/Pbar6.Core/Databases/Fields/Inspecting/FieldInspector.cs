using Microsoft.Extensions.Logging;
using Pbar6.Core.Problems;

namespace Pbar6.Core.Databases.Fields.Inspecting;

public sealed class FieldInspector(UsedData data, ILogger<FieldInspector> logger)
{
    public async Task<IReadOnlyList<InspectedUse>> Inspect(CancellationToken cancellation) => await Task.WhenAll(data.Uses.Select(use => Inspect(use, cancellation)));

    public async Task EnsureUsable(CancellationToken cancellation)
    {
        var concerns = (await Inspect(cancellation)).SelectMany(inspected => inspected.Concerns.Select(concern => (inspected.Use.Place, Concern: concern))).ToList();
        foreach (var (place, concern) in concerns.Where(entry => entry.Concern.Concern == Concern.ProbablyWrong)) logger.LogWarning("{Place}, {Field}: {Explanation}", place, concern.Field, concern.Explanation);
        var reasons = concerns.Where(entry => entry.Concern.Concern == Concern.CertainlyWrong).Select(entry => $"{entry.Place}, {entry.Concern.Field}: {entry.Concern.Explanation}").Distinct().ToList();
        if (reasons.Count > 0) throw new UserDecisionNeededException($"The script does not fit to the data, so nothing was started:\n  {string.Join("\n  ", reasons)}");
    }

    private static async Task<InspectedUse> Inspect(DataUse use, CancellationToken cancellation) =>
        use.Data is null ? new InspectedUse(use, false, []) : new InspectedUse(use, true, await use.Data.InspectFields(use.Usage, use.Fields, cancellation));
}
