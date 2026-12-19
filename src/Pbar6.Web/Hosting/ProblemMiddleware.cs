using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Pbar6.Scripting.Commands.Output;

namespace Pbar6.Web.Hosting;

public sealed class ProblemMiddleware(RequestDelegate next, ILogger<ProblemMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await next(context);
        }
        catch (OperationCanceledException) when (context.RequestAborted.IsCancellationRequested)
        {
        }
        catch (Exception problem) when (KnownProblem.Includes(problem))
        {
            await Answer(context, StatusCodes.Status409Conflict, KnownProblem.Describe(problem));
        }
        catch (Exception problem)
        {
            logger.LogError(problem, "{Path} failed", context.Request.Path);
            await Answer(context, StatusCodes.Status500InternalServerError, "Something went wrong here. The log of the UI has the details.");
        }
    }

    private static Task Answer(HttpContext context, int status, string problem)
    {
        if (context.Response.HasStarted) return Task.CompletedTask;
        context.Response.StatusCode = status;
        return context.Response.WriteAsJsonAsync(new ProblemView(problem));
    }
}
