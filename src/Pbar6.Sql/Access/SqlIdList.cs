namespace Pbar6.Sql.Access;

public static class SqlIdList
{
    private const int MostIdsPerStatement = 900;

    public static IEnumerable<object[]> Split(IEnumerable<object> ids) => ids.Chunk(MostIdsPerStatement);

    public static string Placeholders(object[] ids) => string.Join(", ", ids.Select((_, index) => $":id{index}"));

    public static IEnumerable<SqlArgument> Arguments(object[] ids) => ids.Select((id, index) => new SqlArgument($"id{index}", id));
}
