using System.Reflection;
using Pbar6.Core.Problems;
using Pbar6.Core.Records.Reading;
using Pbar6.Elasticsearch.Documents.Dates;
using Pbar6.Elasticsearch.Documents;
using Pbar6.Elasticsearch.Targets;
using Pbar6.Scripting.Assembling;
using Pbar6.Scripting.Computation;
using Pbar6.Scripting.Configuration.Data;

namespace Pbar6.Scripting.References.Indices;

public sealed record TypedIndexReference<TDocument>(string Index, bool RefreshesFirst = false) : ISourceReference<TDocument> where TDocument : class
{
    private static readonly JsonSerializerOptions Format = ElasticsearchValueFormat.Default.SerializerOptions;

    public TypedIndexReference<TDocument> RefreshFirst() => this with { RefreshesFirst = true };

    public ConnectedSource Connect(PlatformConnections connections, PropertyInfo? idProperty)
    {
        var index = connections.ConnectIndex(Index);
        var settings = connections.FindIndex(Index);
        var records = new IndexRecordSource(index, FindSortField(settings, idProperty), RefreshesFirst || settings.RefreshBeforeSearch, new SearchDates(settings.DateField, TimeWindow.Everything));
        return new ConnectedSource(Index, records, Format, [new SourceIndexTarget(Index, index, ElasticsearchValueFormat.Default)]) { WritesTo = [settings.DataSource] };
    }

    private SortField FindSortField(IndexSettings settings, PropertyInfo? idProperty)
    {
        if (idProperty is not null) return new SortField(Format.FindName(idProperty), idProperty.PropertyType == typeof(long) || idProperty.PropertyType == typeof(int));
        var idField = settings.IdField ?? throw new UserDecisionNeededException($"Name the field that holds the document ID, with 'idField' for the index '{Index}' in the configuration, or with .Id(document => document.SomeProperty).");
        return new SortField(idField, !settings.IdIsText);
    }
}
