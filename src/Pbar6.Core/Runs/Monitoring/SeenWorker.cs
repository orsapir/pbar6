namespace Pbar6.Core.Runs.Monitoring;

public sealed record SeenWorker(string Name, int SecondsSinceSeen, long HeldChunks);
