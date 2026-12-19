using System.Reflection;
using System.Runtime.InteropServices;
using Pbar6.Core.Problems;

namespace Pbar6.Laptop.Sqlite.Native;

public static class SqliteLibrary
{
    public const string Name = "winsqlite3";

    private static readonly string[] NamesOnLinux = ["libsqlite3.so.0", "libsqlite3.so"];
    private static readonly string[] NamesOnMac = ["libsqlite3.dylib"];

    private static IReadOnlyList<string> NamesHere => OperatingSystem.IsWindows() ? [Name] : OperatingSystem.IsMacOS() ? NamesOnMac : NamesOnLinux;

    public static IntPtr Resolve(string library, Assembly assembly, DllImportSearchPath? search) => library == Name ? Load(NamesHere) : IntPtr.Zero;

    public static IntPtr Load(IReadOnlyList<string> names)
    {
        foreach (var name in names)
            if (NativeLibrary.TryLoad(name, out var library)) return library;
        throw new UserDecisionNeededException($"This computer or image has no SQLite, so it can't simulate and has no laptop databases. Use an image that holds {names[0]}. Images that are based on UBI have it, and for Debian and Ubuntu it is the package libsqlite3-0.");
    }
}
