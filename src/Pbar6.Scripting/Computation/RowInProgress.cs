using Pbar6.Core.Records.Reading;
using Pbar6.Core.Scripts.Wishes;

namespace Pbar6.Scripting.Computation;

public sealed class RowInProgress<TRow>(SourceRecord record) where TRow : class
{
    public SourceRecord Record => record;
    public TRow? Row { get; set; }
    public List<object> JoinedRows { get; } = [];
    public string? NextKey { get; set; }
    public IReadOnlyList<ComputedField> Fields { get; set; } = [];
    public JsonObject? Document { get; set; }
    public Wish? FinalWish { get; private set; }
    public bool IsOpen => FinalWish is null;

    public void Filter() => FinalWish = new FilteredRecord(record.Id);

    public void Fail(string reason) => FinalWish = new FailedRecord(record.Id, reason);

    public void Attempt(Action action)
    {
        if (!IsOpen) return;
        try { action(); }
        catch (JsonException problem) when (problem.Path is not null) { Fail($"{problem.Path.TrimStart('$', '.')} does not fit the record {typeof(TRow).Name}. If it can be empty, write '?' behind its type"); }
        catch (Exception problem) { Fail($"the script failed: {problem.GetType().Name}: {problem.Message}"); }
    }

    public ComputedRow Finish() => new(record, Fields, Document, FinalWish);
}
