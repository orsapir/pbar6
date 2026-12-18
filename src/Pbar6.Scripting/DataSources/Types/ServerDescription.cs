namespace Pbar6.Scripting.DataSources.Types;

public sealed record ServerDescription(string Product, string Version, bool IsSupported, string? Advice = null)
{
    public static ServerDescription Unknown(string product) => new(product, "unknown version", true);
}
