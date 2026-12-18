using System.Diagnostics;
using Microsoft.Extensions.Logging;

namespace Pbar6.Tests.Running;

public sealed class TestRunner(ILogger<TestRunner> logger)
{
    public async Task<int> Run(IReadOnlyList<TestCase> selected)
    {
        var failures = 0;
        foreach (var test in selected)
        {
            var stopwatch = Stopwatch.StartNew();
            try
            {
                await test.Execute();
                logger.LogInformation("passed  {Seconds,6:N1} s  {Test}", stopwatch.Elapsed.TotalSeconds, test.Name);
            }
            catch (Exception problem)
            {
                failures++;
                logger.LogInformation("FAILED  {Seconds,6:N1} s  {Test}\n        {Problem}", stopwatch.Elapsed.TotalSeconds, test.Name, problem is TestFailedException ? problem.Message : problem);
            }
        }
        logger.LogInformation("{Passed} of {All} tests passed", selected.Count - failures, selected.Count);
        return failures == 0 ? 0 : 1;
    }
}
