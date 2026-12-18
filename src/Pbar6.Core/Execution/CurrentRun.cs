using Pbar6.Core.Runs;
using Pbar6.Core.Scripts;

namespace Pbar6.Core.Execution;

public sealed class CurrentRun
{
    private (RunInfo Info, ReflowScript Script)? opened;

    public RunInfo Info => Opened.Info;

    public ReflowScript Script => Opened.Script;

    private (RunInfo Info, ReflowScript Script) Opened => opened ?? throw new InvalidOperationException("The run was not opened yet.");

    public void Open(RunInfo info, ReflowScript script) => opened = (info, script);
}
