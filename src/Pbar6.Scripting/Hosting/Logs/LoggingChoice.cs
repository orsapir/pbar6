using Pbar6.Core.Problems;
using Pbar6.Scripting.Commands.Permitting;
using Pbar6.Scripting.Configuration;
using Pbar6.Scripting.Configuration.Loading;

namespace Pbar6.Scripting.Hosting.Logs;

public static class LoggingChoice
{
    public const string FormatVariable = "PBAR6_LOG_FORMAT";

    public static LoggingSettings Read() => Choose(ReadSettings(), Environment.GetEnvironmentVariable(FormatVariable), CommandStarter.IsInPod);

    public static LoggingSettings Choose(LoggingSettings settings, string? wantedFormat, bool isInPod) =>
        settings with { Format = wantedFormat is { Length: > 0 } ? wantedFormat : isInPod ? settings.Format : LoggingSettings.PlainFormat };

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
