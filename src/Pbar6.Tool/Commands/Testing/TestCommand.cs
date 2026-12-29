using Pbar6.Core.Problems;
using Pbar6.Scripting.Commands.Choosing;
using Pbar6.Scripting.Commands.Output;
using Pbar6.Scripting.Commands.Permitting;
using Pbar6.Scripting.Configuration;
using Pbar6.Scripting.Configuration.Loading;
using Pbar6.Tool.Testing;

namespace Pbar6.Tool.Commands.Testing;

public sealed class TestCommand(TestSteps steps, PlatformSettings settings, CommandArguments arguments, ICommandOutput output) : INamedCommand
{
    private const string Everything = "all";

    private static readonly IReadOnlyList<TestStep> Steps = TestStep.All;

    public static string Name => "test";

    public static string Description => "Tests pbar itself in small steps, with made-up records and never in production. 'pbar test' lists the steps and does nothing, 'pbar test 1' does the first one";

    public static bool ChangesOnlyOwnTables(CommandArguments arguments) => true;

    public async Task<int> Execute(CancellationToken cancellation)
    {
        if (settings.IsProduction) throw new UserDecisionNeededException($"The test never runs in production, and {SettingsFiles.CurrentPlace} is production. Choose another place, such as: pbar test --on load");
        if (arguments.FindWord(0) is not { } word) return List();
        if (word == Everything) return await DoAll(cancellation);
        if (!int.TryParse(word, out var number) || number < 1 || number > Steps.Count) throw new UserDecisionNeededException($"There is no step '{word}'. 'pbar test' lists them.");
        return await Do(number, cancellation);
    }

    private int List()
    {
        output.Show($"pbar tests itself on {SettingsFiles.CurrentPlace}, in {Steps.Count} small steps. It uses made-up records. Your data stays as it is, and nothing happens in production.");
        for (var index = 0; index < Steps.Count; index++)
        {
            if (index == 0 || Steps[index - 1].Part != Steps[index].Part) output.Show($"{Steps[index].Part}:");
            output.Show($"  {index + 1,2}  {Steps[index]}");
        }
        output.Show($"Nothing was started. Begin with the first step: {DescribeCommand(1)}");
        return ExitCode.Success;
    }

    private async Task<int> DoAll(CancellationToken cancellation)
    {
        for (var number = 1; number <= TestSteps.LastWithoutPerson; number++)
            if (await Do(number, cancellation) is var exitCode and not ExitCode.Success) return exitCode;
        return ExitCode.Success;
    }

    private async Task<int> Do(int number, CancellationToken cancellation)
    {
        var step = Steps[number - 1];
        output.Show($"Step {number} of {Steps.Count}: {step}");
        try
        {
            if (step.OnlyOnComputer && CommandStarter.IsInPod) throw new UserDecisionNeededException("This step works only on a computer, and not in the pages in OpenShift.");
            var result = await steps.Do(number, cancellation);
            output.Show($"{(result.WaitsForPerson ? "YOUR DECISION" : "PASSED")}. {result.Text}");
            if (result.WaitsForPerson) return ExitCode.NeedsDecision;
        }
        catch (Exception problem) when (KnownProblem.Includes(problem) && !cancellation.IsCancellationRequested)
        {
            output.Show($"Step {number} DID NOT PASS. {KnownProblem.Describe(problem)}");
            return ExitCode.Problem;
        }
        output.Show(number < Steps.Count
            ? $"Next, step {number + 1}: {Steps[number]}. Type: {DescribeCommand(number + 1)}"
            : $"That was the last step. Next, look at some real records with a script of your own, which changes nothing: pbar SCRIPT try --on {SettingsFiles.CurrentPlace}");
        return ExitCode.Success;
    }

    private static string DescribeCommand(int number) => $"pbar test {number} --on {SettingsFiles.CurrentPlace}";
}
