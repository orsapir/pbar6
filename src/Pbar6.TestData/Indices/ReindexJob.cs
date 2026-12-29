namespace Pbar6.TestData.Indices;

public sealed class ReindexJob(IOrderIndex index)
{
    private const int MostCounts = 10;
    private static readonly TimeSpan PauseBetweenCounts = TimeSpan.FromMilliseconds(200);

    public async Task Run(string oldIndex, string newIndex, Func<Task> beforeSwitch, bool keepsOldIndex = false)
    {
        await index.CreateIndexWithoutAlias(newIndex);
        await index.CopyAll(oldIndex, newIndex);
        await beforeSwitch();
        await WaitForEqualCounts(oldIndex, newIndex);
        await index.SwitchAlias(oldIndex, newIndex);
        if (!keepsOldIndex) await index.DeleteIndex(oldIndex);
    }

    private async Task WaitForEqualCounts(string oldIndex, string newIndex)
    {
        for (var attempt = 1; ; attempt++)
        {
            var (oldCount, newCount) = (await index.Count(oldIndex), await index.Count(newIndex));
            if (oldCount == newCount) return;
            if (attempt == MostCounts) throw new InvalidOperationException($"{oldIndex} has {oldCount} documents and {newIndex} has {newCount}.");
            await Task.Delay(PauseBetweenCounts);
        }
    }
}
