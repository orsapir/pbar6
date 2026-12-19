using Pbar6.Oracle;
using Pbar6.Sql.Access;
using Pbar6.TestData;
using Pbar6.TestData.Indices;
using Pbar6.TestData.Topics;

namespace Pbar6.LaptopServer.Playgrounds;

public sealed class RealPlayground : IPlayground
{
    private const string SearchAddress = "http://localhost:9200/";
    private const string KafkaAddress = "localhost:9092";
    private const string IndexPrefix = "demo";
    private const string NormalRefreshInterval = "1s";
    private const string UserPrefix = "PBAR6_DEMO_";
    private const string AdministratorPasswordFile = "laptop-secrets/oracle-password";
    private const string ConnectionFilePrefix = "laptop-secrets/oracle-demo-";

    private readonly HttpClient http = new() { BaseAddress = new Uri(SearchAddress) };

    public string Description => $"Oracle users that start with {UserPrefix} and indices that start with '{IndexPrefix}-' on {SearchAddress}";

    public async Task<SqlDatabase> CreateEmptyDatabase(string name)
    {
        var sandbox = new OracleSandbox(File.ReadAllText(AdministratorPasswordFile).Trim());
        var user = UserPrefix + name.ToUpperInvariant();
        if (await sandbox.HasUser(user)) await sandbox.DropUser(user);
        var connection = await sandbox.CreateUser(user);
        await File.WriteAllTextAsync(ConnectionFilePrefix + name, connection);
        return OracleConnector.Connect(connection);
    }

    public async Task<IOrderIndex> CreateEmptyIndex(string prefix)
    {
        var index = new ElasticsearchOrderIndex(http, prefix.Length == 0 ? IndexPrefix : $"{IndexPrefix}-{prefix.TrimEnd('-')}", NormalRefreshInterval);
        await index.DeleteAll();
        return index;
    }

    public async Task<(string Address, string Topic)> CreateEmptyTopic(string topic)
    {
        var name = $"{IndexPrefix}.{topic}";
        await RealTopics.CreateEmpty(KafkaAddress, name);
        return (KafkaAddress, name);
    }

    public void Dispose() => http.Dispose();
}
