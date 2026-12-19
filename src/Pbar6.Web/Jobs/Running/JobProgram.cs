using Pbar6.Scripting.Configuration;

namespace Pbar6.Web.Jobs.Running;

public sealed record JobProgram(string? ProjectPath, IReadOnlyList<string> Words, string Place)
{
    public string LogFormat { get; init; } = LoggingSettings.PlainFormat;
}
