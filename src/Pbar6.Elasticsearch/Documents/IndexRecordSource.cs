using Pbar6.Core.Databases.Fields.Inspecting;
using Pbar6.Core.Databases.Fields;
using Pbar6.Core.Databases.Sources;
using Pbar6.Elasticsearch.Documents.Dates;
using Pbar6.Elasticsearch.Indices;
using Pbar6.Elasticsearch.Schemas.Fields;

namespace Pbar6.Elasticsearch.Documents;

public sealed class IndexRecordSource(ElasticsearchIndex index, SortField sortField, bool refreshFirst = false, SearchDates? dates = null)
    : ElasticsearchRecordSource(index.Client, index.Family, index.ReadAlias, index.Schemas, sortField, refreshFirst, dates), IInspectableFields
{
    private readonly IndexFieldInspector inspector = new(index, sortField.Name);

    public Task<IReadOnlyList<FieldConcern>> InspectFields(FieldUsage usage, IReadOnlyList<UsedField> fields, CancellationToken cancellation) =>
        inspector.InspectFields(usage, fields, cancellation);

    protected override IDatedSource With(SearchDates otherDates) => new IndexRecordSource(index, Order, RefreshesFirst, otherDates);
}
