namespace Pbar6.Tool.Testing;

public sealed class TestSteps(RunTest run, ScheduleTest schedule, TestLeftovers leftovers)
{
    public const string Script = "pbar-test";
    public const int LastWithoutPerson = 9;

    private readonly Func<CancellationToken, Task<TestResult>>[] steps =
    [
        run.AskServers, run.FindTables, run.Look, run.PlayCrashes, run.Run, run.RunAgain,
        schedule.Add, schedule.Watch, schedule.Pause,
        run.Deploy,
        leftovers.PutAway,
    ];

    public Task<TestResult> Do(int number, CancellationToken cancellation) => steps[number - 1](cancellation);
}
