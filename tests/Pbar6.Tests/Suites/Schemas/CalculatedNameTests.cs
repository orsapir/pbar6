using Pbar6.Core.Problems;
using Pbar6.Elasticsearch.Naming;
using Pbar6.Elasticsearch.Naming.Calculating;
using Pbar6.IndexNames;
using Pbar6.Tests.Running;
using Pbar6.Tests.World.Clocks;

namespace Pbar6.Tests.Suites.Schemas;

public static class CalculatedNameTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 19, 8, 0, 0, TimeSpan.Zero);

    public static IReadOnlyList<TestCase> All { get; } =
    [
        new("the size of an order decides its index", SizeDecidesIndex),
        new("a calculation can build the whole name from fields and the current time", CalculationBuildsWholeName),
        new("a calculation that fails or gives nothing is a reason, and no index is guessed", FailedCalculationIsReason),
        new("a calculation can't change the document, and a field with the same name is not mixed up", CalculationIsSeparate),
        new("an index with a calculated name is replaced by its next version", CalculatedNamesHaveVersions),
        new("two calculations with the same name are refused", SameNameTwiceIsRefused),
    ];

    private static Task SizeDecidesIndex()
    {
        foreach (var (document, expected) in new[]
        {
            ("""{ "createdAt": "2026-03-05T10:00:00Z", "amount": 500 }""", "orders-v4-large-2026"),
            ("""{ "createdAt": "2026-03-05T10:00:00Z", "amount": 499.99 }""", "orders-v4-small-2026"),
            ("""{ "createdAt": "2026-03-05T10:00:00Z" }""", "size() gave no value, and it is part of the name of its index"),
        })
            Expect.Equal(expected, FindName("orders-{version}-{size()}-{yyyy}", document, new OrderSize()), $"index of {document}");
        return Task.CompletedTask;
    }

    private static Task CalculationBuildsWholeName()
    {
        const string Pattern = "orders-{version}-{place()}";
        Expect.Equal("orders-v4-vip", FindName(Pattern, """{ "customerId": 7, "createdAt": "2020-01-01T00:00:00Z" }""", new Place()), "index of an important customer");
        Expect.Equal("orders-v4-2026-12", FindName(Pattern, """{ "customerId": 8, "createdAt": "2026-12-01T00:00:00Z" }""", new Place()), "index of this month");
        Expect.Equal("orders-v4-old", FindName(Pattern, """{ "customerId": 8, "createdAt": "2026-11-30T23:59:59Z" }""", new Place()), "index of last month");
        return Task.CompletedTask;
    }

    private static Task FailedCalculationIsReason()
    {
        const string Document = """{ "createdAt": "2026-03-05T10:00:00Z", "amount": "a lot" }""";
        Expect.That(FindName("orders-{version}-{size()}-{yyyy}", Document, new OrderSize()).Contains("size(), which is part of the name of its index, could not be calculated"), "the reason of the failure");
        Expect.That(FindName("orders-{version}-{region()}-{yyyy}", Document, new OrderSize()).Contains("nothing calculates region()"), "the name of the missing calculation");
        return Task.CompletedTask;
    }

    private static Task CalculationIsSeparate()
    {
        var document = new JsonObject { ["createdAt"] = "2026-03-05T10:00:00Z", ["kind"] = "web", ["amount"] = 12.5m };
        var before = document.ToJsonString();
        Expect.Equal("orders-v4-web-changed-2026", CreateHomes("orders-{version}-{kind}-{kind()}-{yyyy}", new ChangingKind()).Find(document).Home!.NameFor("v4"), "name with the field and the calculation");
        Expect.Equal(before, document.ToJsonString(), "document after the calculation");
        return Task.CompletedTask;
    }

    private static Task CalculatedNamesHaveVersions()
    {
        var naming = CreateNaming("orders-{version}-{size()}-{yyyy}");
        Expect.That(naming.IsNewerVersion("orders-v5-large-2026", "orders-v4-large-2026"), "v5 to replace v4 of the same size");
        Expect.That(!naming.IsNewerVersion("orders-v5-small-2026", "orders-v4-large-2026"), "another size not to be replaced");
        return Task.CompletedTask;
    }

    private static Task SameNameTwiceIsRefused() => Expect.Throws<UserDecisionNeededException>(() => Task.FromResult(new CalculatedNameParts([new OrderSize(), new OrderSize()])));

    private static string FindName(string pattern, string document, ICalculatedNamePart part)
    {
        var (home, problem) = CreateHomes(pattern, part).Find((JsonObject)JsonNode.Parse(document)!);
        return home?.NameFor("v4") ?? problem!;
    }

    private static DocumentHomeFinder CreateHomes(string pattern, ICalculatedNamePart part) => new(CreateNaming(pattern), "createdAt", new CalculatedNameParts([part]), new FixedClock(Now));

    private static IndexNaming CreateNaming(string pattern) => new([new IndexNameRule(new IndexNamePattern(pattern))]);

    private sealed class Place : ICalculatedNamePart
    {
        private const long ImportantCustomer = 7;

        public string Name => "place";

        public string? Calculate(JsonObject document, DateTime utcNow)
        {
            if (document["customerId"]?.GetValue<long>() == ImportantCustomer) return "vip";
            var createdAt = document["createdAt"]!.GetValue<DateTimeOffset>().UtcDateTime;
            return createdAt >= new DateTime(utcNow.Year, utcNow.Month, 1, 0, 0, 0, DateTimeKind.Utc) ? $"{createdAt:yyyy-MM}" : "old";
        }
    }

    private sealed class ChangingKind : ICalculatedNamePart
    {
        public string Name => "kind";

        public string? Calculate(JsonObject document, DateTime utcNow)
        {
            document["kind"] = "Changed";
            return document["kind"]!.GetValue<string>();
        }
    }
}
