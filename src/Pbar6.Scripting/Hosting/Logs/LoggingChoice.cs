using Pbar6.Core.Problems;
using Pbar6.Scripting.Configuration;
using Pbar6.Scripting.Configuration.Loading;

namespace Pbar6.Scripting.Hosting.Logs;

public static class LoggingChoice
{
    public static LoggingSettings Read()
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
