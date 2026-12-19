using System.Globalization;
using Pbar6.Core.Problems;
using Pbar6.Core.Records.Reading;

namespace Pbar6.Scripting.Commands.Choosing.Dates;

public static class TimeWindowChoice
{
    public const string FromOption = "from";
    public const string UntilOption = "until";

    private const int DigitsOfSeconds = 10;

    public static TimeWindow Read(CommandArguments arguments)
    {
        var window = new TimeWindow(Parse(FromOption, arguments.Find(FromOption)), Parse(UntilOption, arguments.Find(UntilOption)));
        return window.From >= window.Until ? throw new UserDecisionNeededException($"--{FromOption} must be earlier than --{UntilOption}.") : window;
    }

    private static DateTimeOffset? Parse(string option, string? text)
    {
        if (text is null) return null;
        if (long.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var number) && text.Length > DigitsOfSeconds) return DateTimeOffset.FromUnixTimeMilliseconds(number);
        return DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var time) && text.Contains('-')
            ? time
            : throw new UserDecisionNeededException($"--{option} needs a date such as 2026-12-01 or 2026-12-01T14:30, or a time in milliseconds, but it is '{text}'. Dates without a time zone are UTC.");
    }
}
