using Oracle.ManagedDataAccess.Client;
using Pbar6.Elasticsearch.Requests;
using Pbar6.Oracle;
using Pbar6.Sql.Access;
using Pbar6.TestData;
using Pbar6.TestData.Indices;

namespace Pbar6.Tests.World.Databases;

public sealed class RealDatabases : IWorldDatabases
{
    public const string SearchAddress = "http://localhost:9200/";

    private const string PasswordFileVariable = "PBAR6_ORACLE_PASSWORD_FILE";
    private const string DefaultPasswordFile = "laptop-secrets/oracle-password";

    private static readonly HttpClient Http = new() { BaseAddress = new Uri(SearchAddress) };

    private readonly OracleSandbox sandbox;
    private readonly string user;
    private readonly string connection;
    private readonly ElasticsearchOrderIndex index;

    private RealDatabases(OracleSandbox sandbox, string user, string connection)
    {
        (this.sandbox, this.user, this.connection) = (sandbox, user, connection);
        Orders = Customers = OracleConnector.Connect(connection);
        index = new ElasticsearchOrderIndex(Http, user.ToLowerInvariant());
    }

    public SqlDatabase Orders { get; }

    public SqlDatabase Customers { get; }

    public ElasticsearchClient Search { get; } = new(Http);

    public IOrderIndex Index => index;

    public static async Task<RealDatabases> Create()
    {
        var sandbox = new OracleSandbox(File.ReadAllText(Environment.GetEnvironmentVariable(PasswordFileVariable) ?? DefaultPasswordFile).Trim());
        var user = "T" + Guid.NewGuid().ToString("N")[..12].ToUpperInvariant();
        return new RealDatabases(sandbox, user, await sandbox.CreateUser(user));
    }

    public async ValueTask DisposeAsync()
    {
        OracleConnection.ClearPool(new OracleConnection(connection));
        await index.DeleteAll();
        await sandbox.DropUser(user);
    }
}
