using System.Reflection;
using Pbar6.Core.Problems;
using Pbar6.Kafka.Topics;
using Pbar6.Scripting.Assembling;
using Pbar6.Scripting.Computation.Lookups;
using Pbar6.Scripting.References;
using Pbar6.Sql.Access;

namespace Pbar6.Kafka.Storing.Reading;

public sealed record StoredTopicReference<TRow>(string Topic) : ISourceReference<TRow>, ILookupReferenceOf<TRow> where TRow : class
{
    public ConnectedSource Connect(PlatformConnections connections, PropertyInfo? idProperty)
    {
        var settings = connections.FindTopic(Topic);
        var store = settings.Store ?? throw new UserDecisionNeededException($"The topic '{Topic}' has no 'store' in the settings, so its messages are not kept.");
        return new ConnectedSource(Topic, new StoredMessageSource(connections.Connect<SqlDatabase>(store.DataSource), store.Table), MessageFormat.Create(settings.FieldNames).SerializerOptions, []);
    }

    public IRowLookup Connect(PlatformConnections connections)
    {
        var connected = Connect(connections, null);
        return new SourceRowLookup(Topic, typeof(TRow), connected.Records, connected.RowFormat);
    }
}
