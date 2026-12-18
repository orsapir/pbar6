using Pbar6.Core.Storage.WorkStorage;

namespace Pbar6.Core.Scripts;

public interface IComputationWithMemory : IRecordComputation
{
    IRecordComputation RememberAnswersOf(long runId, IAnswerMemory memory);
}
