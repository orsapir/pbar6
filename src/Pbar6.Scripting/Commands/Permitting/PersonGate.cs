using Pbar6.Core.Problems;
using Pbar6.Scripting.Commands.Output;
using Pbar6.Scripting.Configuration;

namespace Pbar6.Scripting.Commands.Permitting;

public sealed class PersonGate(PlatformSettings settings, CommandStarter starter, IPersonWindow window, ICommandOutput output)
{
    public void EnsureAllowed(string command, bool changesData, bool mayDelete, bool onlyOwnTables)
    {
        var questions = PersonQuestion.List(starter.Place, changesData && settings.IsProduction, mayDelete);
        if (questions.Count == 0) return;
        if (starter.IsClaudeCode) throw new UserDecisionNeededException(LeaveItToPerson(command, questions.Count));
        if (starter.ReadAnswer is { } readAnswer) Ask(command, questions, onlyOwnTables, readAnswer);
        else if (!starter.IsPagesOrPod)
            throw new UserDecisionNeededException($"pbar6 has to ask a person here, and can't, so '{command}' was not started. Type it in a terminal of your own, on Windows in PowerShell, or start it in the pages.");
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

    private static string Count(int questions) => questions == 1 ? "one question" : $"{questions} questions";

    private string LeaveItToPerson(string command, int questions) => window.TryOpen(starter.Words)
        ? $"""
            Only a person can answer for '{command}'. A new window opened on their screen, with {Count(questions)}. It starts when they answered, and not before.
            Tell them to look for the window "pbar asks you", and say in one sentence what will change. When they say that it has ended, read {PersonWindow.TextFile}: it has everything that the window said. Do not start this command again.
            """
        : $"""
            Only a person can answer for '{command}', so nothing was started.
            Show the person the whole command. They type it in a terminal of their own, not in Claude Code and not in the terminal of an editor. pbar then asks them {Count(questions)}. Claude Code can look at the result, for a run with 'status'.
            """;

    private void Ask(string command, IReadOnlyList<PersonQuestion> questions, bool onlyOwnTables, Func<string?> readAnswer)
    {
        output.Show($"Nothing starts before you answered {Count(questions.Count)}.");
        output.Show($"  What: pbar {(starter.Words.Count > 0 ? string.Join(' ', starter.Words) : command)}");
        foreach (var where in WhereDataChanges.Describe(settings, onlyOwnTables)) output.Show($"  Where: {where}");
        for (var number = 1; number <= questions.Count; number++)
        {
            output.Show($"{number} of {questions.Count}: {questions[number - 1].Text}, and press Enter:");
            if (!questions[number - 1].IsAnsweredBy(readAnswer())) throw new UserDecisionNeededException("That is another answer, so nothing was started.");
        }
    }
}
