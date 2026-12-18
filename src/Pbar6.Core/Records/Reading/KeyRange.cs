namespace Pbar6.Core.Records.Reading;

public sealed record KeyRange(string? AfterId, string? UpToId)
{
    public static readonly KeyRange Everything = new(null, null);
}
