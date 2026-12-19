using Pbar6.Core.Storage.RunStorage;
using Pbar6.Core.Storage.WorkStorage;

namespace Pbar6.Core.Storage;

public sealed record TaskStorage(
    IStorageSchema Schema,
    IRunRepository Runs,
    IRunControl Control,
    IRunReports Reports,
    IChunkQueue Chunks,
    IWorkerRegistry Workers,
    IHistoryRepository Histories,
    IAnswerMemory Answers,
    ISentMessages SentMessages,
    IRunCleaner Cleaner);
