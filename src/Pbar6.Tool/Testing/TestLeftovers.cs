using Pbar6.Core.Execution.Safety;
using Pbar6.MadeUp;
using Pbar6.Scripting.Commands.Choosing;
using Pbar6.Scripting.Configuration.Loading;
using Pbar6.Tool.Schedules;

namespace Pbar6.Tool.Testing;

public sealed class TestLeftovers(ScheduleStore store, NotesTarget notes, CommandArguments arguments)
{
    public async Task<TestResult> PutAway(CancellationToken cancellation)
    {
        var schedules = (await store.ReadAll(cancellation)).Where(schedule => schedule.Script == TestSteps.Script).ToList();
        var records = await notes.Count(cancellation);
        if (schedules.Count == 0 && records == 0) return new("Nothing is left of this test.");
        if (!arguments.Has(DeletePermission.Option))
            return new($"""
                This test added {records} made-up records and {schedules.Count} schedule, all in the tables of pbar. They harm nobody, and nothing was deleted.
                This deletes exactly them, and asks you before: pbar test {arguments.FindWord(0)} --{DeletePermission.Option} --on {SettingsFiles.CurrentPlace}
                """, WaitsForPerson: true);
        foreach (var schedule in schedules) await store.Delete(schedule.Id, cancellation);
        await notes.DeleteAll(cancellation);
        return new($"{records} made-up records and {schedules.Count} schedule were deleted, and nothing else.");
    }
}
