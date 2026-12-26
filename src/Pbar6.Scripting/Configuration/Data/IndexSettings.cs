using System.ComponentModel;
using Pbar6.Elasticsearch.Naming;

namespace Pbar6.Scripting.Configuration.Data;

public sealed record IndexSettings
{
    [Description("Name of the Elasticsearch data source")]
    public required string DataSource { get; init; }

    [Description("The alias behind which the readable indices are, such as read-orders")]
    public required string ReadAlias { get; init; }

    [Description("The field that holds the document ID. Needed when a script reads from the index")]
    public string? IdField { get; init; }

    [Description("True when the ID field is text and not a number")]
    public bool IdIsText { get; init; }

    [Description("How the real indices are named, newest documents first. Only {version} differs between an index and the one that replaces it")]
    public IReadOnlyList<IndexNameSettings> Names { get; init; } = [];

    [Description("The field with the time that decides in which index a new document belongs, such as createdAt. It is read as UTC")]
    public string? DateField { get; init; }

    [Description("Every schema version, with the fields that have another name there. Scripts always use the first name. An index with a version that is not here is never read or written")]
    public IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> Schemas { get; init; } = new Dictionary<string, IReadOnlyDictionary<string, string>>();

    [Description("While a reindex runs, every change is also written to the next index. Needs names")]
    public bool WriteBothDuringReindex { get; init; } = true;

    [Description("Refreshes the index before it is searched, so documents written a moment ago are found")]
    public bool RefreshBeforeSearch { get; init; }

    [Description("One index or alias for all new records, when their own fields do not decide it")]
    public string? IndexForNewRecords { get; init; }

    internal bool DecidesPlaceByDocument => DateField is not null || DescribeNaming().DependsOnDocument;

    internal IndexNaming DescribeNaming() => new(Names.Select(name => new IndexNameRule(new IndexNamePattern(name.Pattern), name.LastMonths, name.LastDays)).ToList());
}
