namespace Pbar6.Oracle;

internal static class OracleProblems
{
    public const int UniqueConstraintViolated = 1;
    public const int TableIsMissing = 942;
    public const int StatementCancelled = 1013;

    public static readonly IReadOnlySet<int> BelongToOneRow = new HashSet<int> { UniqueConstraintViolated, 1400, 1401, 1407, 1438, 1722, 1830, 1840, 1843, 2290, 2291, 2292, 12899 };

    public static readonly IReadOnlySet<int> Transient = new HashSet<int> { 54, 60, 1012, 1033, 1034, 1089, 1090, 3113, 3114, 3135, 8177, 12154, 12170, 12514, 12516, 12520, 12528, 12537, 12541, 25408, 50000 };
}
