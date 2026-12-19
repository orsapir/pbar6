namespace Pbar6.Core.Databases.Messages;

public interface IFormatExamples
{
    Task<IReadOnlyList<JsonObject>> ReadExamples(CancellationToken cancellation);
}
