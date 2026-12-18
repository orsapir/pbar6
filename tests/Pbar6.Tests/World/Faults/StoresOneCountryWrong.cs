using Pbar6.Laptop.ElasticsearchStandIn.Faults;

namespace Pbar6.Tests.World.Faults;

public sealed class StoresOneCountryWrong(string wrongId) : IStandInFaults
{
    public bool IsBusy(string id) => false;

    public JsonObject ChangeBeforeStoring(string id, JsonObject source)
    {
        if (id == wrongId && source["country"] is not null) source["country"] = "??";
        return source;
    }
}
