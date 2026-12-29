using Pbar6.Core.Databases.Sources;
using Pbar6.Core.Problems;
using Pbar6.Core.Records.Reading;
using Pbar6.Core.Records.Writing;
using Pbar6.MadeUp;
using Pbar6.Tests.Running;
using Pbar6.Tests.World;
using Pbar6.Tests.World.Clocks;
using Pbar6.Tests.World.Contracts;

namespace Pbar6.Tests.Suites.SelfTest;

public static class MadeUpRecordTests
{
    private const int Minutes = 60;
    private const string UnknownId = "1";

    private static readonly DateTimeOffset Now = DateTimeOffset.Parse("2026-12-29T18:30:20Z");
    private static readonly TimeWindow LastHour = new(Now.AddMinutes(-Minutes), Now);

    public static IReadOnlyList<TestCase> All { get; } =
    [
        new("the made-up records of the test keep the contract of a source", SourceKeepsContract),
        new("the made-up records of the test keep the contract of a target, in the memory table of pbar6", TargetKeepsContract),
        new("the made-up records end now, whatever dates somebody wants", RecordsEndNow),
        new("the made-up records never exist in production", NothingInProduction),
    ];

    private static Task SourceKeepsContract() => SourceContract.Check(Open(LastHour), Enumerable.Range(1, Minutes).Select(minute => $"{Now.AddMinutes(minute - Minutes).ToUnixTimeSeconds() / 60}").ToList(), UnknownId);

    private static async Task TargetKeepsContract()
    {
        await using var world = await TestWorld.Create(5);
        var notes = new NotesTarget(world.OrderDatabase);
        await notes.WriteUnchanged([RecordChange.Add("29", new JsonObject { ["minuteId"] = 29, ["note"] = "old" }), RecordChange.Add("30", new JsonObject { ["minuteId"] = 30 })], CancellationToken.None);
        await TargetContract.Check(notes, "29", UnknownId, "note");
        Expect.Equal(2L, await notes.Count(CancellationToken.None), "notes");
        await notes.DeleteAll(CancellationToken.None);
        Expect.Equal(0L, await notes.Count(CancellationToken.None), "notes at the end");
    }

    private static async Task RecordsEndNow()
    {
        Expect.Equal((long)Minutes, await Open(new TimeWindow(LastHour.From, Now.AddYears(1))).CountAll(CancellationToken.None), "records until next year");
        Expect.Equal(0L, await Open(new TimeWindow(Now.AddDays(1), Now.AddDays(2))).CountAll(CancellationToken.None), "records of tomorrow");
        Expect.Equal(1440L, await Open(TimeWindow.Everything).CountAll(CancellationToken.None), "records without dates, which are those of one day");
    }

    private static async Task NothingInProduction()
    {
        var source = Open(LastHour, isProduction: true);
        Func<Task>[] attempts = [() => source.CountAll(CancellationToken.None), () => source.ReadNext(KeyRange.Everything, new BatchLimit(1, long.MaxValue), CancellationToken.None), () => source.ReadByIds([UnknownId], CancellationToken.None), () => source.PeekNext(KeyRange.Everything, CancellationToken.None)];
        foreach (var attempt in attempts) Expect.That((await Expect.Throws<UserDecisionNeededException>(attempt)).Message.Contains("never works in production"), "every way to read them to be refused");
    }

    private static IRecordSource Open(TimeWindow window, bool isProduction = false) => new MinuteSource(new FixedClock(Now), window, isProduction);
}
