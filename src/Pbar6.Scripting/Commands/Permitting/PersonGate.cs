using Pbar6.Core.Problems;
using Pbar6.Scripting.Commands.Output;
using Pbar6.Scripting.Configuration;

namespace Pbar6.Scripting.Commands.Permitting;

public sealed class PersonGate(PlatformSettings settings, CommandStarter starter, ICommandOutput output)
{
    public void EnsureStartedByPerson(string command)
    {
        if (!settings.IsProduction) return;
        if (starter.IsClaudeCode)
            throw new UserDecisionNeededException($"""
                This is production, and Claude Code started '{command}'. Only a person starts it, so nothing was started.
                Show the person the whole command. They type it in a terminal of their own, not in Claude Code and not in the terminal of an editor. Claude Code can look at the result with 'status'.
                """);
        if (starter.ReadAnswer is { } readAnswer) Ask(command, readAnswer);
        else if (!starter.IsPagesOrPod)
            throw new UserDecisionNeededException($"This is production, and pbar6 can't ask a person here, so '{command}' was not started. Type it in a terminal of your own, on Windows in PowerShell, or start it in the pages.");
    }

    public void EnsureMayGoOn(string command)
    {
        if (starter.IsClaudeCode)
            throw new UserDecisionNeededException($"""
                '{command}' goes on until somebody stops it, and Claude Code would wait for it forever. Nothing was started.
                Do it once instead: 'check' for a comparison, 'capture --once' for messages. To let it go on, show the person the command. They type it in a terminal of their own.
                """);
        if (!starter.IsPagesOrPod) output.Show($"'{command}' goes on until you stop it with Ctrl+C.");
    }

    private void Ask(string command, Func<string?> readAnswer)
    {
        output.Show($"PRODUCTION: '{command}' can change data in {starter.Place}. To start it, type the name of the place and press Enter:");
        if (readAnswer()?.Trim() != starter.Place) throw new UserDecisionNeededException($"That is not {starter.Place}, so nothing was started.");
    }
}
