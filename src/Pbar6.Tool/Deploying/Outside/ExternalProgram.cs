using System.ComponentModel;
using System.Diagnostics;
using System.Text;
using Pbar6.Core.Problems;

namespace Pbar6.Tool.Deploying.Outside;

public static class ExternalProgram
{
    public static async Task<(int ExitCode, string Output, string Problem)> Run(ProcessStartInfo start, string? input, CancellationToken cancellation)
    {
        (start.RedirectStandardOutput, start.RedirectStandardError, start.RedirectStandardInput, start.CreateNoWindow) = (true, true, true, true);
        (start.StandardOutputEncoding, start.StandardErrorEncoding) = (Encoding.UTF8, Encoding.UTF8);
        using var process = Start(start);
        var (output, problem) = (process.StandardOutput.ReadToEndAsync(cancellation), process.StandardError.ReadToEndAsync(cancellation));
        if (input is not null) await process.StandardInput.WriteAsync(input);
        process.StandardInput.Close();
        await process.WaitForExitAsync(cancellation);
        return (process.ExitCode, (await output).Trim(), (await problem).Trim());
    }

    private static Process Start(ProcessStartInfo start)
    {
        try
        {
            return Process.Start(start)!;
        }
        catch (Win32Exception)
        {
            throw new UserDecisionNeededException($"The program '{start.FileName}' is needed here, but this computer does not find it. Nothing was started.");
        }
    }
}
