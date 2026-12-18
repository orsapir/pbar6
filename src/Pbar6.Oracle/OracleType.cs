using Pbar6.Core.Problems;
using Pbar6.Scripting.Configuration.Data;
using Pbar6.Scripting.DataSources.Types;
using Pbar6.Sql.Access;

namespace Pbar6.Oracle;

public sealed class OracleType : IDataSourceTypeOf<SqlDatabase>
{
    private const int OldestForThisDriver = 19;

    public string Name => "oracle";

    public string Description => "Oracle 19c or newer with this driver. The connection text has a password, so use 'secretFile'";

    public SqlDatabase Connect(string name, DataSourceSettings settings) => OracleConnector.Connect(settings.ReadConnectionText());

    public async Task<ServerDescription> Describe(string name, DataSourceSettings settings, CancellationToken cancellation)
    {
        var versions = await Connect(name, settings).Query(session => session.Read("select VERSION from PRODUCT_COMPONENT_VERSION where PRODUCT like 'Oracle%'", row => row.Text(0)), cancellation);
        var version = versions.MaxBy(ReadMainNumber) ?? throw new UserDecisionNeededException("Oracle did not tell its version.");
        var isSupported = ReadMainNumber(version) >= OldestForThisDriver;
        return new ServerDescription("Oracle", version, isSupported, isSupported ? null : "Oracle supports this driver only with 19c or newer. For 11.2 to 18c, set OracleDriverVersion in Directory.Build.props to the 2.19 line");
    }

    public static int ReadMainNumber(string version) => int.TryParse(version.Split('.')[0], out var number) ? number : 0;
}
