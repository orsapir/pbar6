using Pbar6.Hermetic.Checking.Chains;
using Pbar6.Scripting.Assembling;

namespace Pbar6.Hermetic.Building;

public sealed class ChainDefinition<TCommon>(string name) where TCommon : class
{
    private static readonly TimeSpan DefaultDelay = TimeSpan.FromMinutes(15);

    public string Name => name;
    public List<Func<PlatformConnections, ChainLink>> Links { get; } = [];
    public TimeSpan AllowedDelay { get; set; } = DefaultDelay;
    public bool SavesDifferences { get; set; }
    public HashSet<string> IgnoredFields { get; } = [];

    public Chain Connect(PlatformConnections connections) => new(name, Links.Select(connect => connect(connections).Without(IgnoredFields)).ToList(), AllowedDelay) { SavesDifferences = SavesDifferences };
}
