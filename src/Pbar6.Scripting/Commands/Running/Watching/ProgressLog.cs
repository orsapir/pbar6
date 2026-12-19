using Microsoft.Extensions.Logging;
using Pbar6.Core.Runs;

namespace Pbar6.Scripting.Commands.Running.Watching;

public sealed class ProgressLog(ILogger<ProgressLog> logger)
{
    public void Write(RunReport report)
    {
        var phase = report.Run.Phase;
        logger.LogInformation("{Phase}: {Read:N0} of about {Records:N0} records, {OpenItems:N0} need a decision, {Processes} processes", phase, report.CountsOf(phase).Read, report.Run.RecordCount, report.OpenItems, report.LiveProcesses);
    }
}
