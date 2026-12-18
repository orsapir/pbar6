namespace Pbar6.Hermetic.Checking.Chains;

public sealed record ChainStep(ChainLink Left, ChainLink Right)
{
    public string Name => $"{Left.Name} -> {Right.Name}";
}
