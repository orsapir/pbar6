using System.Net;

namespace Pbar6.Laptop.ApiStandIn;

public sealed record ApiStandInAnswer(HttpStatusCode Status, JsonObject? Body)
{
    public static ApiStandInAnswer Ok(JsonObject body) => new(HttpStatusCode.OK, body);
}
