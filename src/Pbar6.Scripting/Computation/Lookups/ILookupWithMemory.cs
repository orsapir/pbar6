using Pbar6.Core.Storage.WorkStorage;

namespace Pbar6.Scripting.Computation.Lookups;

public interface ILookupWithMemory : IRowLookup
{
    IRowLookup RememberAnswersOf(long runId, IAnswerMemory memory);
}
