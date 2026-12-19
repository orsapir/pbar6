using Pbar6.Core.Runs;

namespace Pbar6.Scripting.Commands.Running.Starting;

public sealed record StartResult(int ExitCode, RunInfo? Run);
