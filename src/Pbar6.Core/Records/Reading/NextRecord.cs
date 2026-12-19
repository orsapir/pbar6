namespace Pbar6.Core.Records.Reading;

public sealed record NextRecord(string Id, string Position)
{
    public static NextRecord? At(string? id) => id is null ? null : new NextRecord(id, id);
}
