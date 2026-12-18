namespace Pbar6.TestData.Indices;

public sealed class ReindexJob(IOrderIndex index)
{
    public async Task Run(string oldIndex, string newIndex, Func<Task> beforeSwitch)
    {
        await index.CreateIndexWithoutAlias(newIndex);
        await index.CopyAll(oldIndex, newIndex);
        await beforeSwitch();
        var (oldCount, newCount) = (await index.Count(oldIndex), await index.Count(newIndex));
        if (oldCount != newCount) throw new InvalidOperationException($"{oldIndex} has {oldCount} documents and {newIndex} has {newCount}.");
        await index.SwitchAlias(oldIndex, newIndex);
        await index.DeleteIndex(oldIndex);
    }
}
