using System.Net;
using System.Text;

namespace Pbar6.Laptop;

public sealed class LocalHttpServer : IDisposable
{
    private readonly HttpListener listener = new();
    private readonly Func<string, string, (HttpStatusCode Status, JsonObject? Body)> answer;

    public LocalHttpServer(int port, Func<string, string, (HttpStatusCode Status, JsonObject? Body)> answer)
    {
        this.answer = answer;
        listener.Prefixes.Add($"http://localhost:{port}/");
    }

    public void Start()
    {
        listener.Start();
        _ = AcceptRequests();
    }

    public void Dispose() => listener.Close();

    private async Task AcceptRequests()
    {
        while (listener.IsListening)
        {
            try
            {
                var context = await listener.GetContextAsync();
                _ = Task.Run(() => Answer(context));
            }
            catch (Exception problem) when (problem is HttpListenerException or ObjectDisposedException)
            {
                return;
            }
        }
    }

    private (HttpStatusCode Status, JsonObject? Body) AnswerSafely(string path, string question)
    {
        try
        {
            return answer(path, question);
        }
        catch (Exception problem)
        {
            return (HttpStatusCode.InternalServerError, new JsonObject { ["error"] = problem.Message });
        }
    }

    private async Task Answer(HttpListenerContext context)
    {
        try
        {
            using var reader = new StreamReader(context.Request.InputStream, Encoding.UTF8);
            var (status, body) = AnswerSafely(context.Request.Url!.AbsolutePath, await reader.ReadToEndAsync());
            context.Response.StatusCode = (int)status;
            context.Response.ContentType = "application/json";
            await context.Response.OutputStream.WriteAsync(Encoding.UTF8.GetBytes(body?.ToJsonString() ?? ""));
            context.Response.Close();
        }
        catch (Exception problem) when (problem is HttpListenerException or ObjectDisposedException or IOException)
        {
            context.Response.Abort();
        }
    }
}
