using Pbar6.Core.Runs.Progress;
using Pbar6.Sql.Access;

namespace Pbar6.Sql.Storage.Rows;

public static class CountColumns
{
    private static readonly string[] Names = ["READ_COUNT", "WRITTEN_COUNT", "RIGHT_COUNT", "FILTERED_COUNT", "MISSING_COUNT", "GONE_COUNT", "ASIDE_COUNT", "REMOVED_COUNT"];

    public static string List => string.Join(", ", Names);

    public static string Sums => string.Join(", ", Names.Select(name => $"sum({name})"));

    public static string Increments => string.Join(", ", Names.Select(name => $"{name} = {name} + :{name}"));

    public static string Definitions(string numberType) => string.Join(", ", Names.Select(name => $"{name} {numberType} default 0 not null"));

    public static SqlArgument[] Arguments(RecordCounts counts) =>
        [.. Names.Zip(ToValues(counts), (name, value) => new SqlArgument(name, value))];

    public static RecordCounts Read(SqlRow row, int firstColumn)
    {
        var values = Enumerable.Range(firstColumn, Names.Length).Select(row.Number).ToArray();
        return new RecordCounts(values[0], values[1], values[2], values[3], values[4], values[5], values[6], values[7]);
    }

    private static IEnumerable<long> ToValues(RecordCounts counts) =>
        [counts.Read, counts.Written, counts.AlreadyRight, counts.Filtered, counts.Missing, counts.GoneFromSource, counts.PutAside, counts.Removed];
}
