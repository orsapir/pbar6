using System.Text;

namespace Pbar6.Laptop.ElasticsearchStandIn.Endpoints;

public sealed class StandInMessageHandler(StandInApi api) : HttpMessageHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var body = request.Content is null ? "" : await request.Content.ReadAsStringAsync(cancellationToken);
        var (status, answer) = api.Answer(request.RequestUri!.AbsolutePath, body);
        return new HttpResponseMessage(status) { Content = new StringContent(answer.ToJsonString(), Encoding.UTF8, "application/json") };
    }
}
