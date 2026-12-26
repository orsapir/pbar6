using Pbar6.Core.Runs;

namespace Pbar6.Scripting.Commands.Output;

public static class ExitCode
{
    public const int Success = 0;
    public const int Problem = 1;
    public const int NeedsDecision = 2;
    public const int Stopped = 3;
    public const int Refused = 4;

    public static int For(RunState state) => state switch
    {
        RunState.Passed or RunState.Undone => Success,
        RunState.Stopped => Stopped,
        RunState.NeedsDecision => NeedsDecision,
        _ => Problem,
    };
}
