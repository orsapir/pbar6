using System.Data.Common;
using Pbar6.Core.Problems;

namespace Pbar6.Scripting.Commands.Output;

public static class KnownProblem
{
    public static bool Includes(Exception problem) => problem is UserDecisionNeededException or OperationCanceledException || IsConnectionProblem(problem);

    public static string Describe(Exception problem) => IsConnectionProblem(problem)
        ? $"A database or API does not answer as expected: {problem.Message}\nCheck the addresses in the configuration. For the databases with made-up data, start 'pbar6 playground' first."
        : problem.Message;

    private static bool IsConnectionProblem(Exception problem) => problem is DbException or HttpRequestException or TransientProblemException;
}
