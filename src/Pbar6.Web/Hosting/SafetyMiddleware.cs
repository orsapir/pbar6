using Microsoft.AspNetCore.Http;

namespace Pbar6.Web.Hosting;

public sealed class SafetyMiddleware(RequestDelegate next, WebSettings settings)
{
    private const string ContentPolicy = "default-src 'none'; script-src 'self'; style-src 'self'; img-src 'self' data:; connect-src 'self'; base-uri 'none'; form-action 'none'; frame-ancestors 'none'";

    private static readonly string[] LocalNames = ["localhost", "127.0.0.1"];

    public Task InvokeAsync(HttpContext context)
    {
        var headers = context.Response.Headers;
        (headers.ContentSecurityPolicy, headers.XContentTypeOptions, headers["Referrer-Policy"], headers.CacheControl) = (ContentPolicy, "nosniff", "no-referrer", "no-cache");
        if (!settings.IsDeployed && !LocalNames.Contains(context.Request.Host.Host)) return Refuse(context, "Use http://localhost in the address.");
        return ChangesSomething(context) && PersonName.Find(context) is null ? Refuse(context, "Tell the UI your name first.") : next(context);
    }

    private static bool ChangesSomething(HttpContext context) => !HttpMethods.IsGet(context.Request.Method) && !HttpMethods.IsHead(context.Request.Method);

    private static Task Refuse(HttpContext context, string problem)
    {
        context.Response.StatusCode = StatusCodes.Status400BadRequest;
        return context.Response.WriteAsJsonAsync(new ProblemView(problem));
    }
}
