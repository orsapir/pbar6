using System.Diagnostics;
using System.Text;
using Pbar6.Scripting.Commands.Permitting;
using Pbar6.Scripting.Configuration.Loading;
using Pbar6.Scripting.Hosting.Logs;

namespace Pbar6.Web.Jobs.Running;

public static class ProcessWatcher
{
    private const string MemoryShareVariable = "DOTNET_GCHeapHardLimitPercent";
    private const string ShareOfEachJob = "16";

    public static async Task<int> Watch(ProcessStartInfo start, string place, string logFormat, Action<string, bool> show, CancellationToken stopping)
    {
        (start.RedirectStandardInput, start.RedirectStandardOutput, start.RedirectStandardError, start.CreateNoWindow) = (true, true, true, true);
        (start.StandardOutputEncoding, start.StandardErrorEncoding) = (Encoding.UTF8, Encoding.UTF8);
        start.Environment[SettingsFiles.PlaceVariable] = place;
        start.Environment[LoggingChoice.FormatVariable] = logFormat;
        start.Environment[MemoryShareVariable] = ShareOfEachJob;
        start.Environment[CommandStarter.PagesVariable] = "yes";
        using var process = Process.Start(start)!;
        process.StandardInput.Close();
        await using var stop = stopping.Register(() => Kill(process));
        await Task.WhenAll(ReadLines(process.StandardOutput, text => show(text, false)), ReadLines(process.StandardError, text => show(text, true)));
        await process.WaitForExitAsync(CancellationToken.None);
        return process.ExitCode;
    }

    private static async Task ReadLines(StreamReader reader, Action<string> show)
    {
        while (await reader.ReadLineAsync() is { } line) show(line);
    }

    private static void Kill(Process process)
    {
        try { process.Kill(entireProcessTree: true); }
        catch (InvalidOperationException) { }
    }
}
