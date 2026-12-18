using Pbar6.Laptop.ApiStandIn;

namespace Pbar6.TestData.Apis;

public static class MadeUpApis
{
    public const string RiskPath = "/risk/score";
    public const string DeliveryPath = "/delivery/estimate";

    public static ApiStandInAnswer Answer(string path, JsonObject document) => path switch
    {
        RiskPath => ApiStandInAnswer.Ok(DescribeRisk(document["amount"]!.GetValue<double>())),
        DeliveryPath => ApiStandInAnswer.Ok(new JsonObject { ["days"] = DaysFor(document["customerId"]!.GetValue<long>()) }),
        _ => new ApiStandInAnswer(System.Net.HttpStatusCode.NotFound, null),
    };

    public static string LevelFor(double amount) => amount > 500 ? "high" : "normal";

    public static int ScoreFor(double amount) => (int)(amount / 10);

    public static int DaysFor(long customerId) => (int)(customerId % 7) + 1;

    private static JsonObject DescribeRisk(double amount) => new() { ["level"] = LevelFor(amount), ["score"] = ScoreFor(amount) };
}
