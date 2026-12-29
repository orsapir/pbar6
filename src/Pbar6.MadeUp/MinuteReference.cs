using System.Reflection;
using Pbar6.Core.Records.Reading;
using Pbar6.Elasticsearch.Documents;
using Pbar6.Scripting.Assembling;
using Pbar6.Scripting.References;

namespace Pbar6.MadeUp;

public sealed record MinuteReference : ISourceReference<Minute>
{
    public ConnectedSource Connect(PlatformConnections connections, PropertyInfo? idProperty) =>
        new("made-up records", new MinuteSource(TimeProvider.System, TimeWindow.Everything, connections.IsProduction), ElasticsearchValueFormat.Default.SerializerOptions, []);
}
