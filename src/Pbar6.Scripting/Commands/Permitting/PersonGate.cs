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

    private void Ask(string command, Func<string?> readAnswer)
    {
        output.Show($"PRODUCTION: '{command}' can change data in {starter.Place}. To start it, type the name of the place and press Enter:");
        if (readAnswer()?.Trim() != starter.Place) throw new UserDecisionNeededException($"That is not {starter.Place}, so nothing was started.");
    }
}
