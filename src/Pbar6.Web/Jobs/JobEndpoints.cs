using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Pbar6.Web.Hosting;
using Pbar6.Web.Jobs.Contracts;

namespace Pbar6.Web.Jobs;

public static class JobEndpoints
{
    public static void MapJobs(this IEndpointRouteBuilder routes)
    {
        routes.MapGet("/api/jobs", (JobCatalog jobs) => jobs.ReadAll());
        routes.MapPost("/api/jobs", (JobRequest request, HttpContext context, JobCatalog jobs) => jobs.Start(request, PersonName.Require(context)));
        routes.MapPost("/api/jobs/safe-steps", (StepsRequest steps, HttpContext context, JobCatalog jobs) => jobs.StartSafeSteps(steps, PersonName.Require(context)));
        routes.MapGet("/api/jobs/{id}", (string id, long? after, JobCatalog jobs) =>
        {
            var job = jobs.Get(id);
            var lines = job.ReadAfter(after ?? 0);
            return new { Job = job.Describe(), Lines = lines };
        });
        routes.MapPost("/api/jobs/{id}/stop", (string id, HttpContext context, JobCatalog jobs) => jobs.Stop(id, PersonName.Require(context)));
    }
}
