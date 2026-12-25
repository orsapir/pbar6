using Pbar6.Oracle;
using Pbar6.Sql.Access;

namespace Pbar6.TestData;

public sealed class OracleSandbox(string administratorPassword)
{
    private const string AddressVariable = "PBAR6_ORACLE_ADDRESS";
    private const string DefaultAddress = "localhost:1521/FREEPDB1";
    private const string Tablespace = "PBAR6_TESTS";

    private readonly SqlDatabase administration = OracleConnector.Connect(DescribeConnection("system", administratorPassword));

    public async Task<string> CreateUser(string user)
    {
        var password = "P" + Guid.NewGuid().ToString("N")[..20];
        await CreateTablespaceIfMissing();
        await Administer($"create user {user} identified by {password} default tablespace {Tablespace} quota unlimited on {Tablespace}");
        await Administer($"grant create session, create table to {user}");
        return DescribeConnection(user, password);
    }

    public Task DropUser(string user) => Administer($"drop user {user} cascade");

    public Task<bool> HasUser(string user) => administration.Query(async session =>
        await session.ReadNumber("select count(*) from ALL_USERS where USERNAME = :username", ("username", user)) > 0, CancellationToken.None);

    private static string DescribeConnection(string user, string password) => $"User Id={user};Password={password};Data Source={Environment.GetEnvironmentVariable(AddressVariable) ?? DefaultAddress};Max Pool Size=60;Connection Timeout=30";

    private Task CreateTablespaceIfMissing() => Administer($"""
        declare
          already_there exception;
          pragma exception_init(already_there, -1543);
          folder varchar2(500);
        begin
          select substr(FILE_NAME, 1, instr(FILE_NAME, '/', -1)) into folder from DBA_DATA_FILES where TABLESPACE_NAME = 'SYSTEM' and rownum = 1;
          execute immediate 'create tablespace {Tablespace} datafile ''' || folder || '{Tablespace.ToLowerInvariant()}.dbf'' size 200m autoextend on next 100m maxsize 3g';
        exception
          when already_there then null;
        end;
        """.ReplaceLineEndings("\n"));

    private Task Administer(string sql) => administration.Change(session => session.Execute(sql), CancellationToken.None);
}
