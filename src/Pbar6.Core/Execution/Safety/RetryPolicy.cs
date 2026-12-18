using System.Data.Common;
using Microsoft.Extensions.Logging;
using Pbar6.Core.Problems;

namespace Pbar6.Core.Execution.Safety;

public sealed class RetryPolicy(Backoff backoff, ILogger<RetryPolicy> logger)
{
    private const int MostTries = 12;

    public static bool IsTransient(Exception problem) => problem
        is TransientProblemException
        or HttpRequestException
        or TimeoutException
        or IOException
        or DbException { IsTransient: true }
        or TaskCanceledException { InnerException: TimeoutException };

    public async Task<T> Run<T>(Func<Task<T>> action, CancellationToken cancellation)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                return await action();
            }
            catch (Exception problem) when (IsTransient(problem) && attempt < MostTries && !cancellation.IsCancellationRequested)
            {
                logger.LogWarning("Trying again, attempt {Attempt}: {Problem}", attempt, problem.Message);
                await backoff.Wait(attempt, cancellation);
            }
        }
    }

    public Task Run(Func<Task> action, CancellationToken cancellation) =>
        Run(async () => { await action(); return true; }, cancellation);
}
