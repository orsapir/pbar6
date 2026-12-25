using Pbar6.Core.Problems;
using Pbar6.Core.Records.Reading;

namespace Pbar6.Hermetic.Checking.Chains;

public sealed record Chain
{
    public Chain(string name, IReadOnlyList<ChainLink> links, TimeSpan allowedDelay)
    {
        if (links.Count < 2) throw new UserDecisionNeededException($"The check '{name}' needs at least two data sources.");
        (Name, Links, AllowedDelay) = (name, links, allowedDelay);
        if (Steps.FirstOrDefault(step => step.Left.Listable is null && step.Right.Listable is null) is { } step)
            throw new UserDecisionNeededException($"{step.Name} can't be compared, because neither side can list its records. Put a table, an index or a file next to the API.");
    }

    public string Name { get; init; }

    public IReadOnlyList<ChainLink> Links { get; }

    public TimeSpan AllowedDelay { get; }

    public bool SavesDifferences { get; init; }

    public Chain During(TimeWindow window) => new(Name, Links.Select(link => link.During(window)).ToList(), AllowedDelay) { SavesDifferences = SavesDifferences };

    public IEnumerable<ChainStep> Steps => Links.Zip(Links.Skip(1), (left, right) => new ChainStep(left, right));
}
