using System.Net;
using System.Text;

namespace Pbar6.Laptop.ApiStandIn;

public sealed class ApiStandInHandler(Func<string, JsonObject, ApiStandInAnswer> answer) : HttpMessageHandler
{
    private int calls;

    public int Calls => calls;

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref calls);
        var question = (JsonObject)JsonNode.Parse(await request.Content!.ReadAsStringAsync(cancellationToken))!;
        var (status, body) = answer(request.RequestUri!.AbsolutePath, question);
        return new HttpResponseMessage(status) { Content = new StringContent(body?.ToJsonString() ?? "", Encoding.UTF8, "application/json") };
    }
}
