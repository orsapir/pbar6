namespace Pbar6.Laptop.ElasticsearchStandIn.Faults;

public interface IStandInFaults
{
    bool IsBusy(string id);

    JsonObject ChangeBeforeStoring(string id, JsonObject source);
}
