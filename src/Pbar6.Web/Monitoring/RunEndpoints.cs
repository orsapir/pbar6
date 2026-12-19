using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Pbar6.Web.Scripts;

namespace Pbar6.Web.Monitoring;

public static class RunEndpoints
{
    public static void MapRuns(this IEndpointRouteBuilder routes)
    {
        routes.MapGet("/api/places/{place}/runs", (string place, RunReader runs, CancellationToken cancellation) => runs.ReadNewest(place, cancellation));
        routes.MapGet("/api/places/{place}/runs/{id:long}", (string place, long id, RunReader runs, ScriptVersions versions, CancellationToken cancellation) => runs.Read(place, id, versions.Find, cancellation));
        routes.MapGet("/api/places/{place}/runs/{id:long}/speed", (string place, long id, RunReader runs, CancellationToken cancellation) => runs.ReadSpeed(place, id, cancellation));
    }
}
