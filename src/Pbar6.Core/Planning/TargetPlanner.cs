using Pbar6.Core.Databases.Messages;
using Pbar6.Core.Databases.Targets;
using Pbar6.Core.Histories;
using Pbar6.Core.Records.Writing;
using Pbar6.Core.Scripts;
using Pbar6.Core.Scripts.Wishes;
using Pbar6.Core.Values;

namespace Pbar6.Core.Planning;

public sealed class TargetPlanner(ReflowScript script, bool mayDelete)
{
    private readonly WriteMode mode = script.Mode;

    public TargetPlan PlanMissingRecord(IRecordTarget target, WantedRecord? wanted, RecordHistory? history)
    {
        if (wanted is null) return TargetPlan.NothingToDo;
        if (target is ISendOnlyTarget) return new TargetPlan(RecordChange.Add(wanted.Id, AsStored(target, wanted.FieldsByTarget[target.Name])));
        if (mode != WriteMode.UpdateExisting && target is ISourceBoundTarget) return TargetPlan.NothingToDo;
        if (mode == WriteMode.UpdateExisting) return new TargetPlan(RecordIsMissing: wanted.FieldsByTarget[target.Name].Count > 0);

        var wholeRecord = AsStored(target, wanted.WholeRecordByTarget[target.Name]);
        return new TargetPlan(RecordChange.Add(wanted.Id, wholeRecord), HistoryRecorder.RecordAddition(target.Name, wanted.Id, wholeRecord, history));
    }

    public TargetPlan PlanExistingRecord(IRecordTarget target, WantedRecord? wanted, StoredRecord seen, RecordHistory? history)
    {
        if (target is ISendOnlyTarget) return wanted is null ? TargetPlan.NothingToDo : PlanNewerMessage(AsStored(target, wanted.FieldsByTarget[target.Name]), seen);

        var isOurAddition = history?.StillHoldsWhatTheRunAdded(seen.Fields) == true;
        if (wanted is null && isOurAddition) return mayDelete ? new TargetPlan(RecordChange.Remove(seen)) : new TargetPlan(IsLeftover: true);

        var wantedFields = AsStored(target, SelectWantedFields(target.Name, wanted, isOurAddition));
        var newValues = FindNewValues(wantedFields, seen.Fields);
        var updatedHistory = newValues.Count > 0 ? HistoryRecorder.RecordUpdate(target.Name, seen, newValues, history) : null;
        var fieldsToDrop = new List<string>();
        if (history is not null && !isOurAddition) RestoreFieldsNoLongerWanted(history, wantedFields, seen.Fields, newValues, fieldsToDrop);

        var change = RecordChange.Update(seen, newValues, fieldsToDrop);
        return new TargetPlan(change.ChangesNothing ? null : change, updatedHistory, WrittenByThisRun: history is not null && HoldsPlannedValue(history, wantedFields, seen.Fields));
    }

    private static TargetPlan PlanNewerMessage(JsonObject wantedBody, StoredRecord sent)
    {
        var fieldsToDrop = sent.Fields.Select(field => field.Key).Where(name => !wantedBody.ContainsKey(name)).ToList();
        var change = RecordChange.Update(sent, FindNewValues(wantedBody, sent.Fields), fieldsToDrop);
        return new TargetPlan(change.ChangesNothing ? null : change, WrittenByThisRun: true);
    }

    private JsonObject SelectWantedFields(string target, WantedRecord? wanted, bool isOurAddition)
    {
        if (wanted is null) return [];
        if (isOurAddition) return wanted.WholeRecordByTarget[target];
        return mode == WriteMode.InsertMissing ? [] : wanted.FieldsByTarget[target];
    }

    private static JsonObject FindNewValues(JsonObject wantedFields, JsonObject storedFields) =>
        new(wantedFields
            .Where(field => !JsonValues.AreSame(storedFields[field.Key], field.Value))
            .Select(field => KeyValuePair.Create(field.Key, field.Value?.DeepClone())));

    private static bool HoldsPlannedValue(RecordHistory history, JsonObject wantedFields, JsonObject storedFields) =>
        wantedFields.Any(field => history.Fields.TryGetValue(field.Key, out var past) && past.WasPlanned(storedFields[field.Key]));

    private static void RestoreFieldsNoLongerWanted(RecordHistory history, JsonObject wantedFields, JsonObject storedFields, JsonObject newValues, List<string> fieldsToDrop)
    {
        foreach (var (name, past) in history.Fields)
        {
            if (wantedFields.ContainsKey(name) || !past.WasPlanned(storedFields[name]) || past.IsBackToBefore(storedFields, name)) continue;
            if (past.ExistedBeforeRun) newValues[name] = past.ValueBeforeRun?.DeepClone();
            else if (!history.AddedByRun) fieldsToDrop.Add(name);
        }
    }

    private static JsonObject AsStored(IRecordTarget target, JsonObject fields) =>
        new(fields.Select(field => KeyValuePair.Create(field.Key, target.ValueFormat.AsStored(field.Value)?.DeepClone())));
}
