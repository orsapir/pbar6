namespace Pbar6.Tool.Repository.Programs;

public sealed class TemporaryCopy : IAsyncDisposable
{
    private const int TriesToDelete = 10;
    private static readonly TimeSpan PauseBetweenTries = TimeSpan.FromMilliseconds(100);

    private readonly DirectoryInfo folder = Directory.CreateTempSubdirectory("pbar6-");

    private TemporaryCopy()
    {
    }

    public string Path => folder.FullName;

    public static async Task<TemporaryCopy> Create(string original)
    {
        var copy = new TemporaryCopy();
        try
        {
            CopyFolder(new DirectoryInfo(original), copy.folder);
            return copy;
        }
        catch
        {
            await copy.DisposeAsync();
            throw;
        }
    }

    public async ValueTask DisposeAsync()
    {
        for (var attempt = 1; attempt <= TriesToDelete; attempt++)
        {
            try
            {
                folder.Delete(true);
                return;
            }
            catch (Exception problem) when (problem is IOException or UnauthorizedAccessException)
            {
                await Task.Delay(PauseBetweenTries);
            }
        }
    }

    private static void CopyFolder(DirectoryInfo from, DirectoryInfo to)
    {
        foreach (var file in from.GetFiles()) file.CopyTo(System.IO.Path.Combine(to.FullName, file.Name));
        foreach (var child in from.GetDirectories()) CopyFolder(child, to.CreateSubdirectory(child.Name));
    }
}
