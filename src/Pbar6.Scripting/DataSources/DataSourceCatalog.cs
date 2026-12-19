using System.Collections.Concurrent;
using Pbar6.Core.Problems;
using Pbar6.Scripting.Configuration;
using Pbar6.Scripting.DataSources.Types;

namespace Pbar6.Scripting.DataSources;

public sealed class DataSourceCatalog(PlatformSettings settings, SourceNames names, IEnumerable<IDataSourceType> types)
{
    private readonly IReadOnlyDictionary<string, IDataSourceType> typeByName = types.ToDictionary(type => type.Name, StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, Lazy<object>> connections = [];

    public IEnumerable<IDataSourceType> Types => typeByName.Values;

    public IEnumerable<string> UsedNames => connections.Keys;

    public bool Offers<TConnection>(string name) where TConnection : class => FindType(settings.FindDataSource(name).Type) is IDataSourceTypeOf<TConnection>;

    public TConnection Connect<TConnection>(string name) where TConnection : class => ConnectExactly<TConnection>(names.Resolve(name));

    public TConnection ConnectExactly<TConnection>(string name) where TConnection : class
    {
        var source = settings.FindDataSource(name);
        var type = FindType(source.Type) as IDataSourceTypeOf<TConnection> ?? throw new UserDecisionNeededException($"The data source '{name}' has the type {source.Type}, which can't be used in this way.");
        return (TConnection)connections.GetOrAdd(name, _ => new Lazy<object>(() => type.Connect(name, source))).Value;
    }

    public Task<ServerDescription> Describe(string name, CancellationToken cancellation)
    {
        var source = settings.FindDataSource(name);
        return FindType(source.Type).Describe(name, source, cancellation);
    }

    private IDataSourceType FindType(string type) => typeByName.TryGetValue(type, out var found)
        ? found
        : throw new UserDecisionNeededException($"There is no data source type '{type}'. There are: {string.Join(", ", typeByName.Keys)}. 'docs/new-data-source-type.md' shows how to add one.");
}
