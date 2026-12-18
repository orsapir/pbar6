namespace Pbar6.Laptop.Simulation;

public sealed record ScenarioResult(bool IsRight, string Details)
{
    public static ScenarioResult From(IReadOnlyList<string> problems, string whenRight) => problems.Count == 0
        ? new ScenarioResult(true, whenRight)
        : new ScenarioResult(false, $"{problems.Count:N0} problems, for example {problems[0]}");
}
