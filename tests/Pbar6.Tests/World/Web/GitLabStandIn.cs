using System.Net;
using System.Net.Sockets;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.Logging;
using Pbar6.Web.Scripts.Requests;

namespace Pbar6.Tests.World.Web;

public sealed class GitLabStandIn : IAsyncDisposable
{
    private const string Token = "token-of-the-test";

    private readonly WebApplication application;
    private readonly string tokenFile = Path.GetTempFileName();

    private GitLabStandIn(WebApplication application, int port)
    {
        this.application = application;
        File.WriteAllText(tokenFile, Token + "\n");
        Settings = new GitLabSettings(new Uri($"http://localhost:{port}/"), "gateway/pbar6", tokenFile);
    }

    public GitLabSettings Settings { get; }

    public bool RefusesToken { get; set; }

    public List<(string Path, JsonNode? Body)> Requests { get; } = [];

    public static async Task<GitLabStandIn> Start()
    {
        var port = TestPages.FindFreePort();
        var builder = WebApplication.CreateSlimBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.ConfigureKestrel(server => server.Listen(IPAddress.Loopback, port));
        var standIn = new GitLabStandIn(builder.Build(), port);
        standIn.application.Run(standIn.Answer);
        await standIn.application.StartAsync();
        return standIn;
    }

    public async ValueTask DisposeAsync()
    {
        await application.StopAsync();
        await application.DisposeAsync();
        File.Delete(tokenFile);
    }

    private async Task Answer(HttpContext context)
    {
        var path = context.Features.Get<IHttpRequestFeature>()!.RawTarget;
        var body = HttpMethods.IsPost(context.Request.Method) ? await JsonNode.ParseAsync(context.Request.Body) : null;
        Requests.Add((path, body));
        if (RefusesToken || context.Request.Headers["PRIVATE-TOKEN"] != Token)
        {
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            await context.Response.WriteAsJsonAsync(new { message = "401 Unauthorized" });
            return;
        }
        context.Response.StatusCode = body is null ? StatusCodes.Status200OK : StatusCodes.Status201Created;
        await context.Response.WriteAsJsonAsync(new { default_branch = "main", web_url = $"{Settings.Server}gateway/pbar6/-/merge_requests/7" });
    }
}
