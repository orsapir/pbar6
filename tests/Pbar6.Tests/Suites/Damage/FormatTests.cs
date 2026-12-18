using System.Text.Json.Serialization.Metadata;
using Pbar6.Core.Formats;
using Pbar6.Core.Records.Writing;
using Pbar6.Core.Runs;
using Pbar6.Elasticsearch.Documents;
using Pbar6.TestData.Orders;
using Pbar6.Tests.Running;
using Pbar6.Tests.World;
using Pbar6.Tests.World.Faults;

namespace Pbar6.Tests.Suites.Damage;

public static class FormatTests
{
    private const int RecordsPerMistake = 2_000;

    private static readonly IReadOnlyDictionary<string, Action<JsonObject>> Mistakes = new Dictionary<string, Action<JsonObject>>
    {
        ["time in milliseconds"] = document => document["createdAt"] = ToTime(document).ToUnixTimeMilliseconds(),
        ["time in seconds"] = document => document["createdAt"] = ToTime(document).ToUnixTimeSeconds(),
        ["time without milliseconds"] = document => document["createdAt"] = TimeText(document)[..19] + "Z",
        ["time with an offset"] = document => document["createdAt"] = TimeText(document).Replace("Z", "+02:00"),
        ["only the date"] = document => document["createdAt"] = TimeText(document)[..10],
        ["amount as text"] = document => document["amount"] = document["amount"]!.ToJsonString(),
        ["yes or no as text"] = document => document["paid"] = document["paid"]!.ToJsonString(),
        ["one value became a list"] = document => document["createdAt"] = new JsonArray(TimeText(document)),
        ["a value became empty"] = document => document["createdAt"] = null,
        ["a field was renamed"] = document => { document["created_at"] = TimeText(document); document.Remove("createdAt"); },
    };

    public static IReadOnlyList<TestCase> All { get; } =
    [
        new("a time written in milliseconds stops the run before anything is written", MillisecondsStopTheRun),
        new("one record with an unknown format is put aside and does not stop the run", RareFormatIsPutAside),
        .. Mistakes.Select(mistake => new TestCase($"a format mistake is always refused: {mistake.Key}", () => MistakeIsRefused(mistake.Value))),
        new("100,000 correct records are never refused", CorrectRecordsAreAccepted),
    ];

    private static async Task MillisecondsStopTheRun()
    {
        await using var world = await TestWorld.Create(400);
        var wrongFormat = new ElasticsearchValueFormat(new JsonSerializerOptions(JsonSerializerDefaults.Web) { Converters = { new MillisecondsMistakeConverter() }, TypeInfoResolver = new DefaultJsonTypeInfoResolver() });
        var script = world.CreateScript(TestWorld.Define(flow => flow.Set(order => order.CreatedAt, order => order.CreatedAt)), searchFormat: wrongFormat);
        var run = await world.RunToEnd(script);
        Expect.Equal(RunState.Stopped, run.State, "state");
        Expect.That(run.Reason!.Contains("createdAt") && run.Reason.Contains("whole number"), $"a reason that names the field and the format, but it is {run.Reason}");
        await Verify.NothingChanged(world);
    }

    private static Task MistakeIsRefused(Action<JsonObject> makeMistake)
    {
        var guard = new FormatGuard(LearnFormats(), new HashSet<string>());
        foreach (var document in MadeUpData.CreateOrders(RecordsPerMistake, 2).Select(OrderDocuments.ToOldDocument))
        {
            makeMistake(document);
            Expect.That(FindProblem(guard, document) is not null, $"a refusal of {document.ToJsonString()}");
        }
        return Task.CompletedTask;
    }

    private static Task CorrectRecordsAreAccepted()
    {
        var guard = new FormatGuard(LearnFormats(), new HashSet<string>());
        foreach (var document in MadeUpData.CreateOrders(100_000, 3).Select(OrderDocuments.ToOldDocument)) Expect.Equal(null, FindProblem(guard, document), "problem of a correct record");
        return Task.CompletedTask;
    }

    private static string? FindProblem(FormatGuard guard, JsonObject document) => guard.FindUnknownFormat("search", RecordChange.Add("1", document));

    private static FormatProfile LearnFormats()
    {
        var profile = new FormatProfile();
        profile.Learn("search", MadeUpData.CreateOrders(4_000, 1).Select(OrderDocuments.ToOldDocument));
        return FormatProfile.FromJson(profile.ToJson());
    }

    private static async Task RareFormatIsPutAside()
    {
        await using var world = await TestWorld.Create(200);
        await world.RunToEnd(world.CreateScript(TestWorld.FillCountry()));
        var script = world.CreateScript(TestWorld.Define(flow => flow.Set(order => order.Country, order => order.OrderId == 250 ? null : "XX")));
        var report = await world.ReportOn(await world.RunToEnd(script));
        Expect.Equal(RunState.NeedsDecision, report.Run.State, "state");
        Expect.Equal("250", report.FirstItems.Single().RecordId, "record");
        await Verify.EveryOrderIs(world, order => order.OrderId == 250 ? Verify.WithCountry(order) : order with { Country = "XX" });
    }

    private static string TimeText(JsonObject document) => document["createdAt"]!.GetValue<string>();

    private static DateTimeOffset ToTime(JsonObject document) => DateTimeOffset.Parse(TimeText(document));
}
