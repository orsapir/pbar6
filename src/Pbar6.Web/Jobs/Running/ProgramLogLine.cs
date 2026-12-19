using Microsoft.Extensions.Logging;

namespace Pbar6.Web.Jobs.Running;

public sealed record ProgramLogLine(LogLevel Level, string Message, IReadOnlyDictionary<string, object> Fields)
{
    private static readonly string[] OwnFields = ["time", "level", "message"];

    public static ProgramLogLine Read(string text, bool isProblem)
    {
        try
        {
            if (JsonNode.Parse(text) is JsonObject line && line["message"]?.GetValue<string>() is { } message && Enum.TryParse<LogLevel>(line["level"]?.GetValue<string>().Replace("Fatal", nameof(LogLevel.Critical)), out var level))
                return new ProgramLogLine(level, message, line.Where(field => field.Value is not null && !OwnFields.Contains(field.Key)).ToDictionary(field => field.Key, field => ReadValue(field.Value!)));
        }
        catch (Exception problem) when (problem is JsonException or InvalidOperationException)
        {
        }
        return new ProgramLogLine(isProblem ? LogLevel.Warning : LogLevel.Information, text, new Dictionary<string, object>());
    }

    public void WriteTo(ILogger logger, string run)
    {
        using var scope = logger.BeginScope(Fields);
        logger.Log(Level, "{Run}: {Text}", run, Message);
    }

    private static object ReadValue(JsonNode value) => value is JsonValue simple && simple.TryGetValue<long>(out var number) ? number : value is JsonValue text && text.TryGetValue<string>(out var content) ? content : value.ToJsonString();
}
