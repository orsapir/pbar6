using Pbar6.Core.Checking;
using Pbar6.Core.Databases.Messages;
using Pbar6.Core.Databases.Targets;
using Pbar6.Core.Records.Reading;
using Pbar6.Core.Scripts;
using Pbar6.Core.Scripts.Wishes;
using Pbar6.Core.Values;

namespace Pbar6.Laptop.Simulation;

public static class OutcomeVerifier
{
    public static async Task<IReadOnlyList<string>> FindProblems(SimulatedWorld world, SimulationSample sample, CancellationToken cancellation, IReadOnlyCollection<string>? changedByOthers = null, IReadOnlyCollection<string>? takenAway = null)
    {
        var current = (await world.Script.Source.ReadByIds(world.Source.Ids, cancellation)).ToList();
        var wishes = await world.Script.Computation.Compute(current, cancellation);
        var problems = new List<string>();
        foreach (var target in world.Script.Targets)
        {
            var writtenFields = world.Script.Computation.ListWrittenFields(target.Name).ToHashSet();
            foreach (var wish in wishes)
            {
                if (world.Targets[target.Name].Find(wish.Id) is not { } stored)
                {
                    if (target is ISendOnlyTarget && wish is WantedRecord) problems.Add($"record {wish.Id} was not sent to {target.Name}");
                    continue;
                }
                var before = sample.StoredByTarget[target.Name].GetValueOrDefault(wish.Id);
                var staysAsItWas = world.Script.Mode == WriteMode.InsertMissing && before is not null && (target is ISourceBoundTarget || takenAway?.Contains(wish.Id) != true);
                if (staysAsItWas) problems.AddRange(FindOverwrittenFields(target.Name, wish.Id, before!, stored.Fields, writtenFields));
                else if (wish is WantedRecord wanted) problems.AddRange(FindWrongValues(target.Name, wish.Id, wanted.FieldsByTarget[target.Name], stored.Fields, target.ValueFormat.AsStored));
                if (changedByOthers?.Contains(wish.Id) != true && before is not null) problems.AddRange(FindTouchedFields(target.Name, wish.Id, before, stored.Fields, writtenFields));
            }
        }
        return problems;
    }

    private static IEnumerable<string> FindWrongValues(string target, string id, JsonObject wanted, JsonObject stored, Func<JsonNode?, JsonNode?> asStored) =>
        from field in wanted
        where ValueMeaning.Differs(asStored(field.Value), stored[field.Key])
        select $"{field.Key} of record {id} in {target} is {ValueMeaning.Show(stored[field.Key])} and not {ValueMeaning.Show(field.Value)}";

    private static IEnumerable<string> FindOverwrittenFields(string target, string id, JsonObject before, JsonObject after, HashSet<string> writtenFields) =>
        from name in writtenFields.Count > 0 ? writtenFields : before.Select(field => field.Key).Union(after.Select(field => field.Key))
        where !JsonValues.AreSame(before[name], after[name])
        select $"{name} of record {id} in {target} was changed, but the script only adds missing records";

    private static IEnumerable<string> FindTouchedFields(string target, string id, JsonObject before, JsonObject after, HashSet<string> writtenFields) =>
        from name in before.Select(field => field.Key).Union(after.Select(field => field.Key))
        where writtenFields.Count > 0 && !writtenFields.Contains(name) && !JsonValues.AreSame(before[name], after[name])
        select $"{name} of record {id} in {target} was changed, but the script does not write it";
}
