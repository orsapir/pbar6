using System.Net;
using Pbar6.Tests.Running;
using Pbar6.Tests.World.Web;

namespace Pbar6.Tests.Suites.Web;

public static class PageTests
{
    private static readonly Dictionary<string, string[]> Nothing = [];

    public static IReadOnlyList<TestCase> All { get; } =
    [
        new("the pages open, and begin with the same place as the command line", PagesOpen),
        new("nothing is started for somebody without a name", NameIsNeeded),
        new("the pages ask twice before something changes in production", ProductionIsProtected),
        new("the pages ask before a command may delete, everywhere", DeletingIsAskedFor),
        new("the deployed pages write no files and change no script", DeployedPagesWriteNoFiles),
        new("a script that somebody else changed is not overwritten", OldTextIsNotSaved),
        new("a new script keeps its creator and its files stay in its folder", DraftsAreSafe),
        new("the pages on a computer answer only to that computer", OtherHostsAreRefused),
        new("a place without task tables has no runs, and gets no tables", LookingCreatesNothing),
    ];

    private static async Task PagesOpen()
    {
        await using var pages = await TestPages.Open(isDeployed: true);
        var start = await pages.Browser.GetAsync("");
        Expect.Equal(HttpStatusCode.OK, start.StatusCode, "answer of the first page");
        Expect.That(start.Headers.GetValues("Content-Security-Policy").Single().Contains("script-src 'self'"), "only scripts of the pages to be allowed");
        var places = (await pages.Send(HttpMethod.Get, "api/session")).Body!["places"]!.AsArray();
        Expect.Equal("laptop, broken, load, prod", string.Join(", ", places.Select(place => place!["name"])), "places");
        Expect.That(places[1]!["problem"] is not null && places[3]!["isProduction"]!.GetValue<bool>(), "the broken place and production to be marked");
    }

    private static async Task NameIsNeeded()
    {
        foreach (var name in new[] { "", "--by", "a\nb" })
        {
            await using var pages = await TestPages.Open(isDeployed: true, person: name);
            Expect.That((await pages.FindProblem(HttpMethod.Post, "api/jobs", Start("load", "try"))).Contains("name"), $"the name '{name}' to be refused");
        }
    }

    private static async Task ProductionIsProtected()
    {
        await using (var pages = await TestPages.Open(isDeployed: true))
        {
            foreach (var answers in new string[]?[] { null, [], ["prod"], ["load", "YES"], ["prod", "no"], ["prod", "YES", "DELETE"] })
            {
                var problem = await pages.FindProblem(HttpMethod.Post, "api/jobs", Start("prod", "run", answers));
                Expect.That(problem.Contains("Type the name of the place") && problem.Contains("Type YES") && problem.Contains("nothing was started"), $"both questions after the answers '{string.Join(", ", answers ?? [])}', but it says: {problem}");
            }
            Expect.That((await pages.FindProblem(HttpMethod.Post, "api/jobs", Start("prod", "run", ["prod", "YES"]))).Contains("is empty"), "both right answers to be enough, so that only the dates are missing");
            var asked = (await pages.Send(HttpMethod.Get, "api/places/prod/questions?changesData=true&mayDelete=false")).Body!;
            Expect.Equal("prod, YES", string.Join(", ", asked["questions"]!.AsArray().Select(question => question!["answer"])), "questions for production");
            Expect.That(asked["where"]![0]!.GetValue<string>().StartsWith("db is ", StringComparison.Ordinal), "where data changes");
        }
        await using var watching = await TestPages.Open(isDeployed: true, mayChangeProduction: false);
        Expect.That((await watching.FindProblem(HttpMethod.Post, "api/jobs", Start("prod", "run", ["prod", "YES"]))).Contains("may only look"), "production to be only for looking");
        Expect.That((await watching.FindProblem(HttpMethod.Post, "api/jobs", Start("prod", "stop"))).Contains("may only look"), "a run in production not to be stopped");
    }

    private static async Task DeletingIsAskedFor()
    {
        await using var pages = await TestPages.Open(isDeployed: true);
        var mayDelete = new Dictionary<string, string[]> { ["may-delete"] = ["yes"] };
        Expect.That((await pages.FindProblem(HttpMethod.Post, "api/jobs", Start("load", "run"))).Contains("is empty"), "no question on load, so that only the dates are missing");
        foreach (var answers in new string[]?[] { null, ["YES"] })
            Expect.That((await pages.FindProblem(HttpMethod.Post, "api/jobs", Start("load", "run", answers, mayDelete))).Contains("Type DELETE"), "a run that may delete to ask first, also on load");
        Expect.That((await pages.FindProblem(HttpMethod.Post, "api/jobs", Start("load", "run", ["DELETE"], mayDelete))).Contains("is empty"), "the answer to be enough on load");
        Expect.That((await pages.FindProblem(HttpMethod.Post, "api/jobs", Start("prod", "run", ["prod", "YES"], mayDelete))).Contains("Type DELETE"), "one more question in production");
    }

    private static async Task DeployedPagesWriteNoFiles()
    {
        await using var pages = await TestPages.Open(isDeployed: true);
        Expect.That((await pages.FindProblem(HttpMethod.Post, "api/jobs", new { place = "load", command = "settings", inputs = new { file = new[] { "settings.json" } } })).Contains("writes files"), "an option that writes a file to be refused");
        Expect.That((await pages.FindProblem(HttpMethod.Put, "api/scripts/orders-old/files/Program.cs", new { content = "", version = "" })).Contains("merge request"), "a script not to be changed");
        Expect.That((await pages.FindProblem(HttpMethod.Post, "api/drafts/save", new { name = "orders-new", files = Array.Empty<object>() })).Contains("merge request"), "a new script not to be saved");
    }

    private static async Task OldTextIsNotSaved()
    {
        await using var pages = await TestPages.Open(isDeployed: false);
        var file = (await pages.Send(HttpMethod.Get, "api/scripts/orders-old/files")).Body![0]!;
        var version = file["version"]!.GetValue<string>();
        Expect.Equal(HttpStatusCode.OK, (await pages.Send(HttpMethod.Put, "api/scripts/orders-old/files/Program.cs", new { content = "first", version })).Status, "first change");
        Expect.That((await pages.FindProblem(HttpMethod.Put, "api/scripts/orders-old/files/Program.cs", new { content = "second", version })).Contains("somebody else"), "the second change to be refused");
        Expect.That((await pages.FindProblem(HttpMethod.Put, "api/scripts/orders-old/files/..%2F..%2FPbar6.slnx", new { content = "", version })).Contains("has no file"), "a file outside of the script to be refused");
    }

    private static async Task DraftsAreSafe()
    {
        await using var pages = await TestPages.Open(isDeployed: false, person: "דנה");
        Expect.That((await pages.FindProblem(HttpMethod.Post, "api/drafts", new { place = "load", inputs = new { script = new[] { "orders-old" }, index = new[] { "orders" } } })).Contains("exists already"), "a known name to be refused");
        Expect.That((await pages.FindProblem(HttpMethod.Post, "api/drafts", new { place = "load", inputs = new { script = new[] { "new" }, index = new[] { "orders" } } })).Contains("is a command"), "the name of a command to be refused");
        foreach (var name in new[] { "../evil.cs", "a/b.cs", "run.exe", "..cs" })
            Expect.That((await pages.FindProblem(HttpMethod.Post, "api/drafts/zip", new { name = "orders-new", files = new[] { new { name, content = "" } } })).Contains("can't be used"), $"the file {name} to be refused");
        Expect.Equal(HttpStatusCode.OK, (await pages.Send(HttpMethod.Post, "api/drafts/save", new { name = "orders-new", files = new[] { new { name = "orders-new.csproj", content = "<Project />" }, new { name = "script.json", content = """{ "description": "x", "owner": "דנה" }""" } } })).Status, "saving a script");
        var saved = (await pages.Send(HttpMethod.Get, "api/scripts")).Body!.AsArray().Single(script => script!["name"]!.GetValue<string>() == "orders-new")!;
        Expect.Equal("דנה", saved["owner"]!.GetValue<string>(), "creator");
    }

    private static async Task OtherHostsAreRefused()
    {
        await using var pages = await TestPages.Open(isDeployed: false);
        using var request = new HttpRequestMessage(HttpMethod.Get, "api/session");
        request.Headers.Host = "evil.example";
        Expect.Equal(HttpStatusCode.BadRequest, (await pages.Browser.SendAsync(request)).StatusCode, "answer to another host");
    }

    private static async Task LookingCreatesNothing()
    {
        await using var pages = await TestPages.Open(isDeployed: true);
        Expect.Equal(0, (await pages.Send(HttpMethod.Get, "api/places/load/runs")).Body!.AsArray().Count, "runs");
        Expect.Equal(0, (await pages.Send(HttpMethod.Get, "api/places/load/tables?source=db")).Body!.AsArray().Count, "tables after looking");
    }

    private static object Start(string place, string command, string[]? answers = null, Dictionary<string, string[]>? inputs = null) => new { place, script = "orders-old", command, inputs = inputs ?? Nothing, answers };
}
