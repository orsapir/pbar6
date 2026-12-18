namespace Pbar6.Tests.Running;

public static class Expect
{
    public static void That(bool condition, string expectation)
    {
        if (!condition) throw new TestFailedException($"expected: {expectation}");
    }

    public static void Equal<T>(T expected, T actual, string subject)
    {
        if (!Equals(expected, actual)) throw new TestFailedException($"{subject}: expected {expected}, but it is {actual}");
    }

    public static async Task<TProblem> Throws<TProblem>(Func<Task> action) where TProblem : Exception
    {
        try { await action(); }
        catch (TProblem problem) { return problem; }
        throw new TestFailedException($"expected a {typeof(TProblem).Name}");
    }
}
