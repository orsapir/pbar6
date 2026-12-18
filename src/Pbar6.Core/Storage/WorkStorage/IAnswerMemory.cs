namespace Pbar6.Core.Storage.WorkStorage;

public interface IAnswerMemory
{
    Task<IReadOnlyDictionary<string, string>> Find(long runId, string api, IReadOnlyCollection<string> questionKeys, CancellationToken cancellation);

    Task Save(long runId, string api, IReadOnlyDictionary<string, string> answersByQuestionKey, CancellationToken cancellation);
}
