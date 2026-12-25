using System.Linq.Expressions;
using System.Reflection;
using Pbar6.Core.Databases.Fields;
using Pbar6.Core.Databases.Fields.Inspecting;
using Pbar6.Core.Databases.Sources;
using Pbar6.Core.Problems;
using Pbar6.Core.Records.Reading;
using Pbar6.Hermetic.Checking.Chains;
using Pbar6.Scripting.Assembling;
using Pbar6.Scripting.Computation;
using Pbar6.Scripting.Flows.Rules;
using Pbar6.Scripting.References;

namespace Pbar6.Hermetic.Building;

public static class LinkFactory
{
    public static readonly JsonSerializerOptions CommonFormat = new(JsonSerializerDefaults.Web);

    public static Func<PlatformConnections, ChainLink> Create<TRow, TCommon>(IReaderReference<TRow> reference, Func<TRow, TCommon> toCommon, Expression<Func<TRow, object?>>? date)
        where TRow : class
        where TCommon : class =>
        connections =>
        {
            var reader = reference.ConnectReader(connections);
            var records = date is null ? reader.Records : ChooseDateField(reader, PropertySelector.Find(date));
            return new ChainLink(reader.Name, records, record => ToCommonFields(toCommon(record.Fields.Deserialize<TRow>(reader.RowFormat)!)), new DataUse(reader.Name, FieldUsage.Reads, reader.RowFormat.ListFields(typeof(TRow)), reader.Records as IInspectableFields));
        };

    private static IRecordReader ChooseDateField(ConnectedReader reader, PropertyInfo date) => reader.Records is IDatedSource dated
        ? dated.UseDateField(reader.RowFormat.FindName(date))
        : throw new UserDecisionNeededException($"{reader.Name} can't be limited to dates. Remove its date from the check.");

    private static JsonObject ToCommonFields<TCommon>(TCommon common) => common is JsonObject document
        ? DocumentFields.Flatten(document)
        : (JsonObject)JsonSerializer.SerializeToNode(common, CommonFormat)!;
}
