using Pbar6.Core.Records.Reading;
using Pbar6.Core.Runs;
using Pbar6.Sql.Access;

namespace Pbar6.Sql.Storage.RunTables;

public static class ActiveRunRows
{
    public static string KeyOf(string scriptName, TimeWindow window) => window.IsEverything
        ? scriptName
        : $"{scriptName} {window.From?.ToUnixTimeMilliseconds()}..{window.Until?.ToUnixTimeMilliseconds()}";

    public static Task LetNobodyElseStart(SqlSession session, string scriptName) =>
        session.Execute($"update {RunRows.Table} set SCRIPT_NAME = SCRIPT_NAME where ID = (select min(ID) from {RunRows.Table} where SCRIPT_NAME = :script_name)", ("script_name", scriptName));

    public static async Task<IReadOnlyList<RunInfo>> Read(SqlSession session, string scriptName) =>
        await session.Read($"{RunRows.Select} where SCRIPT_NAME = :script_name and ACTIVE_SCRIPT is not null order by ID", RunRows.Read, ("script_name", scriptName));
}
