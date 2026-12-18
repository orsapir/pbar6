using System.Collections.Concurrent;

namespace Pbar6.Laptop.Sqlite.Native;

public static class SqliteHandlePool
{
    private const int BusyTimeoutMilliseconds = 30_000;

    private static readonly ConcurrentDictionary<string, ConcurrentBag<IntPtr>> IdleHandles = new(StringComparer.OrdinalIgnoreCase);

    public static void CloseIdle(string folder)
    {
        foreach (var (file, handles) in IdleHandles.Where(entry => entry.Key.StartsWith(folder, StringComparison.OrdinalIgnoreCase)))
        {
            IdleHandles.TryRemove(file, out _);
            foreach (var handle in handles) _ = SqliteNative.Close(handle);
        }
    }

    internal static IntPtr Rent(string file) =>
        IdleHandles.TryGetValue(file, out var handles) && handles.TryTake(out var handle) ? handle : Open(file);

    internal static void Return(string file, IntPtr handle) => IdleHandles.GetOrAdd(file, _ => []).Add(handle);

    private static IntPtr Open(string file)
    {
        var result = SqliteNative.Open(SqliteNative.ToUtf8(file), out var handle, SqliteNative.OpenReadWriteCreate, IntPtr.Zero);
        if (result != SqliteNative.Ok) throw new SqliteException($"Cannot open {file}.", result);
        _ = SqliteNative.SetBusyTimeout(handle, BusyTimeoutMilliseconds);
        return handle;
    }
}
