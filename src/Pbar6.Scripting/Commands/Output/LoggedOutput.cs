using Microsoft.Extensions.Logging;

namespace Pbar6.Scripting.Commands.Output;

public sealed class LoggedOutput(ILogger<LoggedOutput> logger) : ICommandOutput
{
    public void Show(string text) => logger.LogInformation("{Text}", text);
}
