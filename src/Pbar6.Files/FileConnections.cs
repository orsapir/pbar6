namespace Pbar6.Files;

public static class FileConnections
{
    public static FileReference<TRow> File<TRow>(string folder, string file) where TRow : class => new(folder, file);
}
