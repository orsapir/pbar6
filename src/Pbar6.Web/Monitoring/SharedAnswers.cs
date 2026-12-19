using System.Collections.Concurrent;
using System.Diagnostics;

namespace Pbar6.Web.Monitoring;

public sealed class SharedAnswers
{
    private static readonly TimeSpan ShortestUse = TimeSpan.FromSeconds(1);

    private readonly ConcurrentDictionary<string, Lazy<Task<Answer>>> answers = [];

    public async Task<T> Get<T>(string question, Func<Task<T>> ask, CancellationToken cancellation) where T : class
    {
        while (true)
        {
            var asked = answers.GetOrAdd(question, _ => new Lazy<Task<Answer>>(() => Measure(ask)));
            var answer = await asked.Value.WaitAsync(cancellation);
            if (Stopwatch.GetTimestamp() < answer.UsableUntil) return answer.Problem is null ? (T)answer.Value! : throw answer.Problem;
            answers.TryRemove(KeyValuePair.Create(question, asked));
        }
    }

    private static async Task<Answer> Measure<T>(Func<Task<T>> ask) where T : class
    {
        var startedAt = Stopwatch.GetTimestamp();
        T? value = null;
        Exception? problem = null;
        try { value = await ask(); }
        catch (Exception found) { problem = found; }
        var use = TimeSpan.FromTicks(Math.Max(ShortestUse.Ticks, Stopwatch.GetElapsedTime(startedAt).Ticks));
        return new Answer(value, problem, Stopwatch.GetTimestamp() + (long)(use.TotalSeconds * Stopwatch.Frequency));
    }

    private sealed record Answer(object? Value, Exception? Problem, long UsableUntil);
}
