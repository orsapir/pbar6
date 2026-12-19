using Microsoft.Extensions.Logging;
using Pbar6.Hermetic.Checking.Chains;

namespace Pbar6.Hermetic.Checking.Confirming;

public sealed class SecondLook(Chain chain, ILogger<SecondLook> logger)
{
    public async Task<IReadOnlyList<FoundDifference>> Confirm(IReadOnlyList<FoundDifference> found, CancellationToken cancellation)
    {
        var steps = chain.Steps.ToDictionary(step => step.Name);
        var confirmed = found.Where(difference => !steps.ContainsKey(difference.Step)).ToList();
        var mayBeLate = found.Where(difference => steps.ContainsKey(difference.Step)).ToList();
        if (mayBeLate.Count == 0) return confirmed;

        await WaitForLateChanges(mayBeLate, cancellation);
        var seenBefore = mayBeLate.Select(Identify).ToHashSet();
        foreach (var group in mayBeLate.GroupBy(difference => difference.Step))
            confirmed.AddRange((await new StepInspector(steps[group.Key]).InspectRecords(group.Select(difference => difference.RecordId).Distinct(), cancellation)).Where(difference => seenBefore.Contains(Identify(difference))));
        return confirmed;
    }

    private async Task WaitForLateChanges(IReadOnlyList<FoundDifference> found, CancellationToken cancellation)
    {
        if (chain.AllowedDelay <= TimeSpan.Zero) return;
        logger.LogInformation("{Records:N0} records of {Chain} differ now. They are compared again in {Minutes:N0} minutes, because a change may still be on its way", found.Select(difference => (difference.Step, difference.RecordId)).Distinct().Count(), chain.Name, chain.AllowedDelay.TotalMinutes);
        await Task.Delay(chain.AllowedDelay, cancellation);
    }

    private static (string Step, string Record, string Field, string Pattern) Identify(FoundDifference difference) => (difference.Step, difference.RecordId, difference.Field, difference.Pattern);
}
