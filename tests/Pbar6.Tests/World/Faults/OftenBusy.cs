using Pbar6.Laptop.ElasticsearchStandIn.Faults;

namespace Pbar6.Tests.World.Faults;

public sealed class OftenBusy : IStandInFaults
{
    private const double BusyShare = 0.5;

    public bool IsBusy(string id) => Random.Shared.NextDouble() < BusyShare;

    public JsonObject ChangeBeforeStoring(string id, JsonObject source) => source;
}
