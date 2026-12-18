using Pbar6.Scripting.Configuration.Data;
using Pbar6.Scripting.DataSources.Types;

namespace Pbar6.Files;

public sealed class FilesType : IDataSourceTypeOf<FileFolder>
{
    public string Name => "files";

    public string Description => "A folder with files that have one JSON record in each line. 'connection' is the folder";

    public FileFolder Connect(string name, DataSourceSettings settings) => new(settings.ReadConnectionText());

    public Task<ServerDescription> Describe(string name, DataSourceSettings settings, CancellationToken cancellation) =>
        Task.FromResult(Connect(name, settings).Exists ? ServerDescription.Unknown("Folder") : throw new DirectoryNotFoundException($"There is no folder {settings.ReadConnectionText()}."));
}
