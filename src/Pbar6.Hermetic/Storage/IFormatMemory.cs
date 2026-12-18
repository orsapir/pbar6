using Pbar6.Core.Formats;

namespace Pbar6.Hermetic.Storage;

public interface IFormatMemory
{
    Task<FormatProfile?> Find(string chain, string link, CancellationToken cancellation);

    Task Save(string chain, string link, FormatProfile profile, CancellationToken cancellation);
}
