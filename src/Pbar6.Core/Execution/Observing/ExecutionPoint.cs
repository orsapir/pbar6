using Pbar6.Core.Execution.Workers;

namespace Pbar6.Core.Execution.Observing;

public enum ExecutionPoint { Heartbeat, ChunkClaimed, RecordsRead, HistorySaved, BeforeWrite, AfterWrite, StepDone, ProgressSaved }
