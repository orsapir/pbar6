using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using Pbar6.Core.Problems;
using Pbar6.Scripting.Commands.Permitting;
using Pbar6.Scripting.Configuration.Loading;
using Pbar6.Tool.Repository;

namespace Pbar6.Tool.Testing;

public sealed class TestWorker(ProjectRunner runner, RepositoryFolder repository)
{
    private const int MostLines = 12;

    private static readonly string WebProject = Path.Combine("src", "Pbar6.Web", "Pbar6.Web.csproj");

    public async Task WorkWhile(Func<Task> work, CancellationToken cancellation)
    {
        if (CommandStarter.IsInPod)
        {
            await work();
            return;
        }
        var project = Path.Combine(repository.Path, WebProject);
        await runner.Prepare(project);
        await runner.Start(project, [], async start =>
        {
            using var process = Process.Start(Describe(start))!;
            var lines = new Queue<string>();
            process.OutputDataReceived += (_, line) => Remember(lines, line.Data);
            process.ErrorDataReceived += (_, line) => Remember(lines, line.Data);
            process.BeginOutputReadLine();
            process.BeginErrorReadLine();
            try
            {
                var working = work();
                if (await Task.WhenAny(working, process.WaitForExitAsync(cancellation)) != working) throw new UserDecisionNeededException($"The program that starts schedules ended suddenly:\n{ReadAll(lines)}");
                await working;
                return true;
            }
            finally
            {
                if (!process.HasExited) process.Kill(entireProcessTree: true);
                await process.WaitForExitAsync(CancellationToken.None);
            }
        });
    }

    private static ProcessStartInfo Describe(ProcessStartInfo start)
    {
        (start.RedirectStandardOutput, start.RedirectStandardError, start.CreateNoWindow) = (true, true, true);
        start.Environment["PBAR6_UI_PORT"] = $"{FindFreePort()}";
        start.Environment["PBAR6_UI_PLACES"] = SettingsFiles.CurrentPlace;
        start.Environment["PBAR6_UI_HELPS_RUNS"] = "true";
        start.Environment["PBAR6_UI_SHOWS_PAGES"] = "false";
        start.Environment["PBAR6_UI_ONLY_SCRIPT"] = TestSteps.Script;
        return start;
    }

    private static int FindFreePort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }

    private static void Remember(Queue<string> lines, string? line)
    {
        if (line is null) return;
        lock (lines)
        {
            lines.Enqueue(line);
            if (lines.Count > MostLines) lines.Dequeue();
        }
    }

    private static string ReadAll(Queue<string> lines)
    {
        lock (lines) return string.Join('\n', lines);
    }
}
