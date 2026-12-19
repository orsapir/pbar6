using Pbar6.Core.Databases.Targets;
using Pbar6.Core.Records.Writing;
using Pbar6.Core.Values;
using Pbar6.Tests.Running;

namespace Pbar6.Tests.World.Contracts;

public static class TargetContract
{
    public static async Task Check(IRecordTarget target, string id, string unknownId, string textField)
    {
        var before = await Read(target, id);
        Expect.Equal(WriteOutcome.Written, await Write(target, RecordChange.Update(before, new JsonObject { [textField] = "first" }, [])), "outcome of a normal change");
        var afterFirst = await Read(target, id);
        Expect.Equal("first", afterFirst.Fields[textField]?.GetValue<string>(), "changed field");
        Expect.That(before.Fields.Where(field => field.Key != textField).All(field => JsonValues.AreSame(field.Value, afterFirst.Fields[field.Key])), "the other fields to stay as they were");

        Expect.Equal(WriteOutcome.ChangedBySomeoneElse, await Write(target, RecordChange.Update(before, new JsonObject { [textField] = "too late" }, [])), "outcome when the record changed since it was read");
        Expect.Equal("first", (await Read(target, id)).Fields[textField]?.GetValue<string>(), "field after a late change");

        var unknown = await target.ReadByIds([unknownId], FieldSelection.WholeRecord, CancellationToken.None);
        Expect.Equal(0, unknown.Count, "records found under an unknown ID");
        await CheckRemovingAndAdding(target, afterFirst, textField);
    }

    private static async Task CheckRemovingAndAdding(IRecordTarget target, StoredRecord stored, string textField)
    {
        Expect.Equal(WriteOutcome.ChangedBySomeoneElse, await Write(target, RecordChange.Add(stored.Id, stored.Fields)), "outcome when an added record is there already");
        var others = new JsonObject { [textField] = "more than one in a batch" };
        var replies = await target.WriteUnchanged([RecordChange.Add(stored.Id, stored.Fields), RecordChange.Update(stored, others, [])], CancellationToken.None);
        Expect.Equal("ChangedBySomeoneElse,Written", string.Join(',', replies.Select(reply => reply.Outcome).Order().Select(outcome => outcome.ToString()).Order(StringComparer.Ordinal)), "outcomes when only one record of a batch is refused");
        stored = await Read(target, stored.Id);
        Expect.Equal(WriteOutcome.Written, await Write(target, RecordChange.Remove(stored)), "outcome of removing");
        Expect.Equal(0, (await target.ReadByIds([stored.Id], FieldSelection.WholeRecord, CancellationToken.None)).Count, "records after removing");
        Expect.Equal(WriteOutcome.ChangedBySomeoneElse, await Write(target, RecordChange.Update(stored, new JsonObject { [textField] = "gone" }, [])), "outcome when the record is gone");
        Expect.Equal(WriteOutcome.Written, await Write(target, RecordChange.Add(stored.Id, stored.Fields)), "outcome of adding");
        Expect.That(JsonValues.AreSame(stored.Fields, (await Read(target, stored.Id)).Fields), "the added record to be complete");
    }

    private static async Task<StoredRecord> Read(IRecordTarget target, string id) =>
        (await target.ReadByIds([id], FieldSelection.WholeRecord, CancellationToken.None)).GetValueOrDefault(id) ?? throw new TestFailedException($"record {id} was not found");

    private static async Task<WriteOutcome> Write(IRecordTarget target, RecordChange change) => (await target.WriteUnchanged([change], CancellationToken.None)).Single().Outcome;
}
