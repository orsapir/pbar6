using Pbar6.Scripting.Apis;
using Pbar6.Scripting.Configuration.Data;

namespace Pbar6.Scripting.DataSources.Types;

public sealed class ApiType : IDataSourceTypeOf<ApiClient>
{
    public string Name => "api";

    public string Description => "An HTTP API that answers JSON. 'connection' is the address";

    public ApiClient Connect(string name, DataSourceSettings settings) => new(name, HttpConnection.Create(settings), settings.ParallelCalls(), settings.MaxCallsPerSecond);

    public async Task<ServerDescription> Describe(string name, DataSourceSettings settings, CancellationToken cancellation)
    {
        using var http = HttpConnection.Create(settings);
        using var response = await http.GetAsync("", HttpCompletionOption.ResponseHeadersRead, cancellation);
        return ServerDescription.Unknown("HTTP API");
    }
}
