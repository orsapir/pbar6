using Pbar6.Core.Databases.Messages;
using Pbar6.Core.Databases.Targets;
using Pbar6.Core.Scripts;

namespace Pbar6.Core.Formats;

public sealed class FormatTeacher(ReflowScript script)
{
    private readonly FormatProfile profile = new();

    public async Task<FormatProfile> Finish(CancellationToken cancellation)
    {
        foreach (var target in script.Targets.OfType<ISendOnlyTarget>()) profile.Learn(target.Name, await target.ReadExamples(cancellation));
        return profile;
    }

    public async Task LearnFromStored(IReadOnlyCollection<string> ids, CancellationToken cancellation)
    {
        foreach (var target in script.Targets.Where(target => target is not ISendOnlyTarget))
            profile.Learn(target.Name, (await target.ReadByIds(ids, FieldSelection.WholeRecord, cancellation)).Values.Select(record => record.Fields));
    }
}
