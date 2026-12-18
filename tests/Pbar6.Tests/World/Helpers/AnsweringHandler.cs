using System.Net;
using System.Text;

namespace Pbar6.Tests.World.Helpers;

public sealed class AnsweringHandler(Func<HttpRequestMessage, string> answer) : HttpMessageHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
        Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(answer(request), Encoding.UTF8, "application/json") });
}
