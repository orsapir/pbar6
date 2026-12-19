namespace Pbar6.Core.Runs.Monitoring;

public sealed record SpeedPoint(DateTimeOffset From, RunPhase Phase, long Records);
