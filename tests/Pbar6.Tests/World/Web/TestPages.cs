using System.Net;
using System.Net.Http.Json;
using System.Net.Sockets;
using Microsoft.AspNetCore.Builder;
using Pbar6.Laptop.Sqlite;
using Pbar6.Sql.Storage.Tables;
using Pbar6.Tool.Repository;
using Pbar6.Web.Hosting;
using Pbar6.Web.Scripts.Requests;

namespace Pbar6.Tests.World.Web;

public sealed class TestPages : IAsyncDisposable
{
    private const string Settings = """{ "isProduction": false, "taskStorage": "db", "dataSources": { "db": { "type": "sqlite", "connection": "pages.db" } } }""";

    private readonly DirectoryInfo folder;
    private readonly WebApplication application;

    private TestPages(DirectoryInfo folder, WebApplication application, HttpClient browser) => (this.folder, this.application, Browser) = (folder, application, browser);

    public HttpClient Browser { get; }

    public static async Task<TestPages> Open(bool isDeployed, bool mayChangeProduction = true, string person = "Dana", GitLabSettings? gitLab = null, bool hasTables = false)
    {
        var folder = Directory.CreateTempSubdirectory("pbar6-pages-");
        Write(folder, "Pbar6.slnx", "");
        Write(folder, "config/shared.json", "{}");
        Write(folder, "config/places/load.json", Settings.Replace("pages.db", Path.Combine(folder.FullName, "pages.db").Replace('\\', '/')));
        Write(folder, "config/places/laptop.json", Settings.Replace("pages.db", Path.Combine(folder.FullName, "laptop.db").Replace('\\', '/')));
        Write(folder, "config/places/prod.json", Settings.Replace("{ \"isProduction\": false,", "{ \"isProduction\": true, \"execution\": { \"maxRecordsPerSecond\": 2000 },"));
        Write(folder, "config/places/broken.json", """{ "isProduction": false, "taskStorrage": "db" }""");
        Write(folder, "scripts/orders-old/orders-old.csproj", "<Project Sdk=\"Microsoft.NET.Sdk\" />");
        Write(folder, "scripts/orders-old/Program.cs", "return await Reflow.Table<Order>(\"ORDERS\").Run(args);\n");
        Write(folder, "scripts/orders-old/script.json", """{ "description": "An old script", "owner": "Noa" }""");
        Write(folder, "scripts/orders-dated/orders-dated.csproj", "<Project Sdk=\"Microsoft.NET.Sdk\" />");
        Write(folder, "scripts/orders-dated/Program.cs", "return await Reflow.Table<Order>(\"ORDERS\").DateField(order => order.CreatedAt).Run(args);\n");
        Write(folder, "scripts/orders-dated/script.json", """{ "description": "A script with dates", "owner": "Noa" }""");
        Write(folder, "scripts/orders-check/orders-check.csproj", "<Project Sdk=\"Microsoft.NET.Sdk\" />");
        Write(folder, "scripts/orders-check/Program.cs", "return await Hermeticity.Chain<Order>(\"orders\").From(Database(\"db\").Table<Order>(\"ORDERS\"), order => order, date: order => order.CreatedAt).Run(args);\n");
        Write(folder, "scripts/orders-check/script.json", """{ "description": "A comparison with dates", "owner": "Noa" }""");
        if (hasTables) await TaskTables.ForRuns(SqliteConnector.Connect(Path.Combine(folder.FullName, "pages.db"))).Create(CancellationToken.None);
        var port = FindFreePort();
        var application = WebProgram.Create(new RepositoryFolder(folder.FullName), new WebSettings(port, isDeployed, [], mayChangeProduction, false, true, 2, gitLab));
        await application.StartAsync();
        var browser = new HttpClient { BaseAddress = new Uri($"http://localhost:{port}/") };
        if (person.Length > 0) browser.DefaultRequestHeaders.Add(PersonName.Header, Uri.EscapeDataString(person));
        return new TestPages(folder, application, browser);
    }

    public async Task<(HttpStatusCode Status, JsonNode? Body)> Send(HttpMethod method, string path, object? body = null)
    {
        using var request = new HttpRequestMessage(method, path) { Content = body is null ? null : JsonContent.Create(body) };
        using var response = await Browser.SendAsync(request);
        var text = await response.Content.ReadAsStringAsync();
        return (response.StatusCode, text.Length == 0 ? null : JsonNode.Parse(text));
    }

    public async Task<string> FindProblem(HttpMethod method, string path, object? body = null) => (await Send(method, path, body)).Body is JsonObject answer ? answer["problem"]?.GetValue<string>() ?? "" : "";

    public async ValueTask DisposeAsync()
    {
        Browser.Dispose();
        await application.StopAsync();
        await application.DisposeAsync();
        try { folder.Delete(true); }
        catch (IOException) { }
    }

    private static void Write(DirectoryInfo folder, string name, string content)
    {
        var path = Path.Combine(folder.FullName, name);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content);
    }

    public static int FindFreePort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }
}
