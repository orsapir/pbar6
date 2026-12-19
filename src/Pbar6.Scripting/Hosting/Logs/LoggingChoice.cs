using Pbar6.Core.Problems;
using Pbar6.Scripting.Configuration;
using Pbar6.Scripting.Configuration.Loading;

namespace Pbar6.Scripting.Hosting.Logs;

public static class LoggingChoice
{
    public const string FormatVariable = "PBAR6_LOG_FORMAT";

    public static LoggingSettings Read()
    {
        var chosen = ReadSettings();
        return Environment.GetEnvironmentVariable(FormatVariable) is { Length: > 0 } format ? chosen with { Format = format } : chosen;
    }

    private static LoggingSettings ReadSettings()
    {
        try
        {
            return SettingsFiles.Load().Settings.Logging;
        }
        catch (Exception problem) when (problem is UserDecisionNeededException or IOException or JsonException)
        {
            return new LoggingSettings();
        }
    }
}
