using Pbar6.Core.Databases.Fields;
using Pbar6.Core.Databases.Fields.Inspecting;
using Pbar6.Hermetic.Checking.Chains;
using Pbar6.Scripting.Assembling;
using Pbar6.Scripting.Computation;
using Pbar6.Scripting.References;

namespace Pbar6.Hermetic.Building;

public static class LinkFactory
{
    public static readonly JsonSerializerOptions CommonFormat = new(JsonSerializerDefaults.Web);

    public static Func<PlatformConnections, ChainLink> Create<TRow, TCommon>(IReaderReference<TRow> reference, Func<TRow, TCommon> toCommon)
        where TRow : class
        where TCommon : class =>
        connections =>
        {
            var reader = reference.ConnectReader(connections);
            return new ChainLink(reader.Name, reader.Records, record => ToCommonFields(toCommon(record.Fields.Deserialize<TRow>(reader.RowFormat)!)), new DataUse(reader.Name, FieldUsage.Reads, reader.RowFormat.ListFields(typeof(TRow)), reader.Records as IInspectableFields));
        };

    private static JsonObject ToCommonFields<TCommon>(TCommon common) => (JsonObject)JsonSerializer.SerializeToNode(common, CommonFormat)!;
}
