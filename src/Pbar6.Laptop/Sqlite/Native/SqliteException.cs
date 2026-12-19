using System.Data.Common;

namespace Pbar6.Laptop.Sqlite.Native;

public sealed class SqliteException(string message, int code) : DbException(message, code)
{
    private const int PrimaryCodeMask = 0xFF;
    private const int Busy = 5;
    private const int Locked = 6;
    private const int UniqueConstraint = 2067;
    private const int PrimaryKeyConstraint = 1555;

    public override bool IsTransient => (ErrorCode & PrimaryCodeMask) is Busy or Locked;

    public bool IsMissingTable => Message.Contains("no such table", StringComparison.Ordinal);

    public bool IsUniqueViolation => ErrorCode is UniqueConstraint or PrimaryKeyConstraint;
}
