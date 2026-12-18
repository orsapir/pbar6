namespace Pbar6.Core.Databases.Targets;

public interface IWarningSource
{
    Task<IReadOnlyList<string>> FindWarnings(CancellationToken cancellation);
}
