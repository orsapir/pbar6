using System.Data.Common;
using Pbar6.Core.Problems;

namespace Pbar6.Scripting.Commands.Output;

public static class KnownProblem
{
    private static readonly string[] RefusedLogins = ["ORA-01017", "ORA-28000", "ORA-28001"];

    public static bool Includes(Exception problem) => problem is UserDecisionNeededException or OperationCanceledException || IsConnectionProblem(problem);

    public static int FindExitCode(Exception problem) => problem is UserDecisionNeededException || IsRefusedLogin(problem) ? ExitCode.Refused : ExitCode.Problem;

    public static string Describe(Exception problem) => IsRefusedLogin(problem)
        ? $"The database refuses this login: {problem.Message}\nCorrect the file or the secret with the login before you try again. After several wrong tries, a database locks the user for everybody."
        : IsConnectionProblem(problem)
        ? $"A database or API does not answer as expected: {problem.Message}\nCheck the addresses in the configuration. For the databases with made-up data, start 'pbar playground' first."
        : problem.Message;

    private static bool IsRefusedLogin(Exception problem) => problem is DbException && RefusedLogins.Any(problem.Message.Contains);

    private static bool IsConnectionProblem(Exception problem) => problem is DbException or HttpRequestException or TransientProblemException;
}
