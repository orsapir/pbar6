namespace Pbar6.Elasticsearch.Naming;

public sealed record IndexNameRule(IndexNamePattern Pattern, int? LastMonths = null, int? LastDays = null)
{
    public bool IsOnlyForRecent => LastMonths is not null || LastDays is not null;

    public DateTime? FindStart(DateTime now) => (LastMonths, LastDays) switch
    {
        ({ } months, _) => new DateTime(now.Year, now.Month, 1, 0, 0, 0, DateTimeKind.Utc).AddMonths(1 - months),
        (_, { } days) => now.Date.AddDays(1 - days),
        _ => null,
    };
}
