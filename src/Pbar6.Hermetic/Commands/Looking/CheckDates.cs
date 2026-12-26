using Pbar6.Core.Problems;
using Pbar6.Core.Records.Reading;
using Pbar6.Scripting.Commands.Choosing;
using Pbar6.Scripting.Commands.Choosing.Dates;

namespace Pbar6.Hermetic.Commands.Looking;

public sealed class CheckDates(CommandArguments arguments, TimeProvider clock)
{
    public const string LastHoursOption = "last-hours";
    public const string EverythingOption = "everything";

    private const int MostHours = 24 * 366;

    public TimeWindow Choose()
    {
        var window = TimeWindowChoice.Read(arguments);
        var hours = arguments.FindNumber(LastHoursOption);
        var wantsEverything = arguments.Has(EverythingOption);
        return (window, hours, wantsEverything) switch
        {
            ({ From: not null, Until: not null }, null, false) => window,
            ({ IsEverything: true }, { } last, false) => TakeLast(last),
            ({ IsEverything: true }, null, true) => window,
            _ => throw new UserDecisionNeededException($"""
                A comparison always needs one time range, so that it never reads more than you want. Choose one of these:
                --{TimeWindowChoice.FromOption} 2026-12-01 --{TimeWindowChoice.UntilOption} 2026-12-02: these dates
                --{LastHoursOption} 24: the last hours before each comparison, for one that goes on, such as 'watch'
                --{EverythingOption}: every record there is
                Nothing was compared. Claude Code asks the person which one, and never guesses.
                """),
        };
    }

    private TimeWindow TakeLast(int hours)
    {
        if (hours is < 1 or > MostHours) throw new UserDecisionNeededException($"--{LastHoursOption} takes 1 to {MostHours} hours, which is one year. Nothing was compared.");
        var now = clock.GetUtcNow();
        return new TimeWindow(now.AddHours(-hours), now);
    }
}
