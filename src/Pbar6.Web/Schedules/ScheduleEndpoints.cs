using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Pbar6.Web.Hosting;
using Pbar6.Web.Schedules.Contracts;

namespace Pbar6.Web.Schedules;

public static class ScheduleEndpoints
{
    private const string Address = "/api/places/{place}/schedules";

    public static void MapSchedules(this IEndpointRouteBuilder routes)
    {
        routes.MapGet(Address, (string place, ScheduleBook book, CancellationToken cancellation) => book.ReadAll(place, cancellation));
        routes.MapPost(Address, (string place, ScheduleRequest request, HttpContext context, ScheduleBook book, CancellationToken cancellation) => book.Add(place, request, PersonName.Require(context), cancellation));
        routes.MapPost(Address + "/{id:long}/pause", (string place, long id, HttpContext context, ScheduleBook book, CancellationToken cancellation) => book.Pause(place, id, PersonName.Require(context), cancellation));
        routes.MapPost(Address + "/{id:long}/resume", (string place, long id, ScheduleAnswers given, HttpContext context, ScheduleBook book, CancellationToken cancellation) => book.Resume(place, id, given.Answers, PersonName.Require(context), cancellation));
        routes.MapPost(Address + "/{id:long}/delete", (string place, long id, ScheduleAnswers given, HttpContext context, ScheduleBook book, CancellationToken cancellation) => book.Delete(place, id, given.Answers, PersonName.Require(context), cancellation));
    }
}
