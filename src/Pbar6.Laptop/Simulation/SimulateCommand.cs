using Pbar6.Core.Execution.Safety;
using Pbar6.Core.Problems;
using Pbar6.Laptop.Simulation.Probing;
using Pbar6.Scripting.Commands.Choosing;
using Pbar6.Scripting.Commands.Output;
using Pbar6.Scripting.Configuration;

namespace Pbar6.Laptop.Simulation;

public sealed class SimulateCommand(PlatformSettings settings, SampleTaker sampler, IEnumerable<IScenario> scenarios, ValueProber prober, CommandArguments arguments, ICommandOutput output) : INamedCommand
{
    private const int DefaultRecords = 300;

    public static string Name => "simulate";

    public static string Description => "Plays dangerous situations and odd values on a copy of some records in memory. Writes to no database. Options: --records, --from, --until, --accept-size for a source with more records than the setting askAboveRecords";

    public async Task<int> Execute(CancellationToken cancellation)
    {
        if (settings.IsProduction) throw new UserDecisionNeededException("This place is production. Simulate on a laptop or on load: --on load");
        if (!arguments.Has(RunSize.AcceptOption)) await sampler.EnsureCanLook(cancellation);
        var sample = await sampler.Take(arguments.FindNumber("records") ?? DefaultRecords, cancellation);
        output.Show($"Simulating with a copy of {sample.Records.Count:N0} records. No database is written.");
        var failures = 0;
        foreach (var scenario in scenarios)
        {
            var result = await Play(scenario, sample, cancellation);
            if (!result.IsRight) failures++;
            output.Show($"  {(result.IsRight ? "right" : "WRONG"),-6} {scenario.Name}. {result.Details}");
        }
        await ShowOddValues(sample, cancellation);
        output.Show(failures == 0 ? "All situations ended right. Read the odd values: only a person knows if they are what you want." : $"{failures} situations ended WRONG.");
        return failures == 0 ? ExitCode.Success : ExitCode.NeedsDecision;
    }

    private static async Task<ScenarioResult> Play(IScenario scenario, SimulationSample sample, CancellationToken cancellation)
    {
        try
        {
            return await scenario.Play(sample, cancellation);
        }
        catch (UserDecisionNeededException problem)
        {
            return new ScenarioResult(false, problem.Message);
        }
    }

    private async Task ShowOddValues(SimulationSample sample, CancellationToken cancellation)
    {
        output.Show("Odd values, one field at a time:");
        foreach (var finding in await prober.Probe(sample, cancellation)) output.Show($"  {finding.Field} is {finding.OddValue}: {finding.Outcome}");
    }
}
