using Pbar6.Core.Databases.Sources;
using Pbar6.Core.Problems;
using Pbar6.Core.Records.Reading;
using Pbar6.Core.Runs;

namespace Pbar6.Core.Execution.Safety;

public static class RunSize
{
    public const string AcceptOption = "accept-size";

    public static async Task EnsureAccepted(RunRequest request, IRecordSource source, ExecutionSettings settings, CancellationToken cancellation)
    {
        if (request.SizeIsAccepted || request.FirstRecords <= settings.AskAboveRecords) return;
        var records = Math.Min(request.FirstRecords ?? long.MaxValue, await source.CountAll(cancellation));
        if (records <= settings.AskAboveRecords) return;
        throw Refuse($"This run is LARGE: it reads {records:N0} records in about {(records + settings.RecordsPerChunk - 1) / settings.RecordsPerChunk:N0} tasks, {Describe(request.Window)}.{DescribeTime(records, settings.MaxRecordsPerSecond)}", request.Window, "started");
    }

    public static async Task EnsureCanLook(IRecordSource source, TimeWindow window, ExecutionSettings settings, CancellationToken cancellation)
    {
        var records = await source.CountAll(cancellation);
        if (records > settings.AskAboveRecords) throw Refuse($"The source is LARGE: it has {records:N0} records, {Describe(window)}. To take some from everywhere, pbar6 looks through all of them first.", window, "read");
    }

    public static UserDecisionNeededException Refuse(string size, TimeWindow window, string whatWasNot) => new($"""
        {size}
        Is that what you want? If not, choose {(window.IsEverything ? "dates with --from and --until" : "fewer days")}. If it is, a person adds '--{AcceptOption}' to the same command. Claude Code shows these numbers to the person first, and never adds it alone.
        Nothing was {whatWasNot}. The setting execution.askAboveRecords says from when pbar6 asks.
        """);

    public static string Describe(TimeWindow window) => window switch
    {
        { IsEverything: true } => "of all time",
        { From: { } from, Until: { } until } => $"{window}, which is {DescribeLength(until - from)}",
        _ => window.ToString(),
    };

    private static string DescribeLength(TimeSpan length) => length < TimeSpan.FromDays(2) ? $"{length.TotalHours:N1} hours" : $"{length.TotalDays:N1} days";

    private static string DescribeTime(long records, int? recordsPerSecond) => recordsPerSecond is { } speed ? $" With at most {speed:N0} records per second, it works for at least {TimeSpan.FromSeconds((double)records / speed).TotalHours:N1} hours, and then checks everything again." : "";
}
