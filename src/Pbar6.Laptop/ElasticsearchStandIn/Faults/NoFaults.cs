namespace Pbar6.Laptop.ElasticsearchStandIn.Faults;

public sealed class NoFaults : IStandInFaults
{
    public bool IsBusy(string id) => false;

    public JsonObject ChangeBeforeStoring(string id, JsonObject source) => source;
}
