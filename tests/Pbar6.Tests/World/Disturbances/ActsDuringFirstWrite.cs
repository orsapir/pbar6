using Pbar6.Laptop.ElasticsearchStandIn.Faults;

namespace Pbar6.Tests.World.Disturbances;

public sealed class ActsDuringFirstWrite : IStandInFaults
{
    private int writes;

    public Action Act { get; set; } = () => { };

    public bool IsBusy(string id) => false;

    public JsonObject ChangeBeforeStoring(string id, JsonObject fields)
    {
        if (Interlocked.Increment(ref writes) == 1) Act();
        return fields;
    }
}
