using Pbar6.Core.Databases.Fields;
using Pbar6.Core.Databases.Fields.Inspecting;
using Pbar6.Elasticsearch.Indices;
using Pbar6.Elasticsearch.Naming;

namespace Pbar6.Elasticsearch.Schemas.Fields;

public sealed class IndexFieldInspector(ElasticsearchIndex index, string? sortField = null) : IInspectableFields
{
    private const string TextType = "text";

    public async Task<IReadOnlyList<FieldConcern>> InspectFields(FieldUsage usage, IReadOnlyList<UsedField> fields, CancellationToken cancellation)
    {
        var family = await index.Family.ReadNow(cancellation);
        var indices = await new IndexFieldReader(index).ReadKnown(family, cancellation);
        return
        [
            .. FindUnknownVersions(family),
            .. FindSortProblems(indices.Where(candidate => family.Readable.Contains(candidate.Index))),
            .. usage == FieldUsage.Writes ? FindReadOnly(indices).Concat(FindUnknownNames(family)) : [],
            .. fields.SelectMany(field => FindMissing(usage, field, indices).Concat(usage == FieldUsage.Writes ? FindWrongKinds(field, indices) : [])),
        ];
    }

    private static IEnumerable<FieldConcern> FindReadOnly(IReadOnlyList<IndexFields> indices) => indices.Where(candidate => candidate.IsReadOnly).ToList() is { Count: > 0 } closed
        ? [new FieldConcern("every field", Concern.WorthALook, $"{closed.Count} of {indices.Count} indices are read-only, such as {closed[0].Index}, so a run can't change their documents. Choose dates without them, or a person opens them with 'index.blocks.write'")]
        : [];

    private IEnumerable<FieldConcern> FindUnknownNames(IndexFamily family) => family.Readable.Where(name => !index.Family.Naming.Matches(name)).ToList() is { Count: > 0 } strangers && family.Readable.Count > 1
        ? [new FieldConcern("every field", Concern.WorthALook, $"{strangers.Count} of {family.Readable.Count} indices fit to no entry of 'names' in the settings, such as {strangers[0]}. So pbar can't see when a job replaces or moves them during a run. The skill index-names finds out the names")]
        : [];

    private IEnumerable<FieldConcern> FindUnknownVersions(IndexFamily family) =>
        family.Readable.Concat(family.NextByCurrent.Values).Where(name => !index.Schemas.Knows(name)).DistinctBy(index.Schemas.FindVersion)
            .Select(name => new FieldConcern("every field", Concern.CertainlyWrong, index.Schemas.DescribeUnknownVersion(name)));

    private IEnumerable<FieldConcern> FindSortProblems(IEnumerable<IndexFields> readable) => sortField is null ? [] : readable
        .Where(candidate => candidate.TypeByPath.GetValueOrDefault(sortField) is null or TextType)
        .Select(candidate => new FieldConcern(sortField, Concern.CertainlyWrong, $"{candidate.Index} can't be sorted by this ID field, because it {(candidate.Has(sortField) ? "is of the type text" : "is not there")}"));

    private IEnumerable<FieldConcern> FindMissing(FieldUsage usage, UsedField field, IReadOnlyList<IndexFields> indices)
    {
        var holders = indices.Where(candidate => Has(candidate, field)).ToList();
        if (holders.Count == 0) return indices.Count == 0 ? [] : [DescribeFieldOfNoIndex(usage, field, indices)];
        var perhapsRenamed = indices.Except(holders)
            .Where(candidate => holders.All(holder => holder.Version != candidate.Version) && holders.Any(holder => SchemaVersionOrder.Instance.Compare(holder.Version, candidate.Version) < 0)).ToList();
        var others = usage == FieldUsage.Writes ? indices.Except(holders).Except(perhapsRenamed).ToList() : [];
        return perhapsRenamed
            .DistinctBy(candidate => candidate.Version)
            .Select(candidate => new FieldConcern(field.Name, candidate.ListsAllFields ? Concern.ProbablyWrong : Concern.WorthALook, $"{candidate.Index} has no {index.Schemas.ToStoredName(candidate.Index, field.Name)}, but {holders[^1].Index} has it. If it was renamed, add it to 'schemas' in the settings"))
            .Concat(others.Count == 0 ? [] : [DescribeFieldOfSomeIndices(field, holders[^1], others, indices.Count)]);
    }

    private FieldConcern DescribeFieldOfSomeIndices(UsedField field, IndexFields holder, IReadOnlyList<IndexFields> others, int all)
    {
        var type = holder.TypeByPath[index.Schemas.ToStoredName(holder.Index, field.Name)];
        var strict = others.Where(candidate => candidate.RefusesNewFields).ToList();
        var consequence = strict.Count == 0 ? "Otherwise Elasticsearch guesses the type from the first value" : $"Otherwise {strict.Count} of them will refuse it, such as {strict[0].Index}";
        return new FieldConcern(field.Name, Concern.WorthALook, $"{others.Count} of {all} indices do not have it yet, such as {others[0].Index}. Add it to their mapping first, as {type} like in {holder.Index}. {consequence}");
    }

    private static FieldConcern DescribeFieldOfNoIndex(FieldUsage usage, UsedField field, IReadOnlyList<IndexFields> indices)
    {
        if (usage == FieldUsage.Writes)
            return indices.FirstOrDefault(candidate => candidate.RefusesNewFields) is { } strict
                ? new FieldConcern(field.Name, Concern.CertainlyWrong, $"{strict.Index} does not have this field and refuses new ones")
                : new FieldConcern(field.Name, Concern.WorthALook, "new in this index");
        return field.MayBeEmpty || indices.Any(candidate => !candidate.ListsAllFields)
            ? new FieldConcern(field.Name, Concern.WorthALook, "no index has this, so it is always empty")
            : new FieldConcern(field.Name, Concern.CertainlyWrong, "no index has this, but the script says that it is never empty");
    }

    private IEnumerable<FieldConcern> FindWrongKinds(UsedField field, IReadOnlyList<IndexFields> indices) => indices
        .Where(candidate => Has(candidate, field) && !Accepts(candidate, index.Schemas.ToStoredName(candidate.Index, field.Name), field.Kind))
        .DistinctBy(candidate => candidate.Version)
        .Select(candidate => new FieldConcern(field.Name, field.Kind == FieldKind.Text ? Concern.ProbablyWrong : Concern.CertainlyWrong, $"{candidate.Index} keeps it as {candidate.TypeByPath[index.Schemas.ToStoredName(candidate.Index, field.Name)]}, which does not fit to the type in the script"));

    private bool Has(IndexFields candidate, UsedField field) => candidate.Has(index.Schemas.ToStoredName(candidate.Index, field.Name));

    private static bool Accepts(IndexFields candidate, string path, FieldKind written)
    {
        if (written == FieldKind.Unknown) return true;
        if (candidate.IsObject(path)) return false;
        var stored = candidate.FindKind(path);
        return stored is FieldKind.Unknown or FieldKind.Text || stored == written || (stored == FieldKind.Time && written is FieldKind.Text or FieldKind.Number);
    }
}
