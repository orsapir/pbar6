using System.Runtime.InteropServices;
using System.Text;

namespace Pbar6.Laptop.Sqlite.Native;

internal static class SqliteNative
{
    public const int Ok = 0;
    public const int RowAvailable = 100;
    public const int Done = 101;
    public const int OpenReadWriteCreate = 0x2 | 0x4;
    public const int IntegerType = 1;
    public const int FloatType = 2;
    public const int NullType = 5;
    public static readonly IntPtr CopyText = new(-1);

    private const string Library = SqliteLibrary.Name;

    static SqliteNative() => NativeLibrary.SetDllImportResolver(typeof(SqliteNative).Assembly, SqliteLibrary.Resolve);

    public static byte[] ToUtf8(string text) => Encoding.UTF8.GetBytes(text + '\0');

    public static string FromUtf8(IntPtr text) => Marshal.PtrToStringUTF8(text) ?? "";

    [DllImport(Library, EntryPoint = "sqlite3_open_v2")]
    public static extern int Open(byte[] file, out IntPtr database, int flags, IntPtr vfs);

    [DllImport(Library, EntryPoint = "sqlite3_close_v2")]
    public static extern int Close(IntPtr database);

    [DllImport(Library, EntryPoint = "sqlite3_busy_timeout")]
    public static extern int SetBusyTimeout(IntPtr database, int milliseconds);

    [DllImport(Library, EntryPoint = "sqlite3_errmsg")]
    public static extern IntPtr LastMessage(IntPtr database);

    [DllImport(Library, EntryPoint = "sqlite3_extended_errcode")]
    public static extern int LastCode(IntPtr database);

    [DllImport(Library, EntryPoint = "sqlite3_changes")]
    public static extern int ChangedRows(IntPtr database);

    [DllImport(Library, EntryPoint = "sqlite3_prepare_v2")]
    public static extern int Prepare(IntPtr database, byte[] sql, int length, out IntPtr statement, IntPtr tail);

    [DllImport(Library, EntryPoint = "sqlite3_step")]
    public static extern int Step(IntPtr statement);

    [DllImport(Library, EntryPoint = "sqlite3_reset")]
    public static extern int Reset(IntPtr statement);

    [DllImport(Library, EntryPoint = "sqlite3_finalize")]
    public static extern int FinalizeStatement(IntPtr statement);

    [DllImport(Library, EntryPoint = "sqlite3_bind_parameter_index")]
    public static extern int FindParameter(IntPtr statement, byte[] name);

    [DllImport(Library, EntryPoint = "sqlite3_bind_null")]
    public static extern int BindNull(IntPtr statement, int index);

    [DllImport(Library, EntryPoint = "sqlite3_bind_int64")]
    public static extern int BindInteger(IntPtr statement, int index, long value);

    [DllImport(Library, EntryPoint = "sqlite3_bind_double")]
    public static extern int BindFloat(IntPtr statement, int index, double value);

    [DllImport(Library, EntryPoint = "sqlite3_bind_text")]
    public static extern int BindText(IntPtr statement, int index, byte[] value, int length, IntPtr destructor);

    [DllImport(Library, EntryPoint = "sqlite3_column_count")]
    public static extern int CountColumns(IntPtr statement);

    [DllImport(Library, EntryPoint = "sqlite3_column_name")]
    public static extern IntPtr ColumnName(IntPtr statement, int column);

    [DllImport(Library, EntryPoint = "sqlite3_column_type")]
    public static extern int ColumnType(IntPtr statement, int column);

    [DllImport(Library, EntryPoint = "sqlite3_column_int64")]
    public static extern long ColumnInteger(IntPtr statement, int column);

    [DllImport(Library, EntryPoint = "sqlite3_column_double")]
    public static extern double ColumnFloat(IntPtr statement, int column);

    [DllImport(Library, EntryPoint = "sqlite3_column_text")]
    public static extern IntPtr ColumnText(IntPtr statement, int column);
}
