using Pbar6.Elasticsearch.Naming;
using Pbar6.Elasticsearch.Naming.Calculating;
using Pbar6.Tests.Running;
using Pbar6.Tests.World.Clocks;

namespace Pbar6.Tests.Suites.Schemas;

public static class IndexNameTests
{
    private static readonly IndexNaming Aging = new(
    [
        new IndexNameRule(new IndexNamePattern("orders-{version}-{yyyy}-{mm}"), LastMonths: 3),
        new IndexNameRule(new IndexNamePattern("orders-{version}-{customer.kind}-{yyyy}")),
    ]);

    private static readonly DocumentHomeFinder Homes = new(Aging, "createdAt", new CalculatedNameParts([]), new FixedClock(new DateTimeOffset(2026, 12, 19, 8, 0, 0, TimeSpan.Zero)));

    public static IReadOnlyList<TestCase> All { get; } =
    [
        new("a document of the last months belongs to the index of its month", RecentDocumentsGoByMonth),
        new("an older document belongs to the index of its field and year", OlderDocumentsGoByField),
        new("a document whose index can't be known is refused with a reason", UnclearDocumentsAreRefused),
        new("each kind of name is only replaced by a newer version of itself", EachNameHasItsOwnVersions),
    ];

    private static Task RecentDocumentsGoByMonth()
    {
        foreach (var (time, expected) in new[] { ("2026-12-19T00:00:00Z", "orders-v4-2026-12"), ("2026-10-01T00:00:00.000Z", "orders-v4-2026-10"), ("2026-10-01T01:30:00+02:00", "orders-v4-web-2026") })
            Expect.Equal(expected, FindName(Create(time, "web")), $"index of {time}");
        Expect.Equal("orders-v4-2026-11", FindName(new JsonObject { ["createdAt"] = new DateTimeOffset(2026, 11, 5, 0, 0, 0, TimeSpan.Zero).ToUnixTimeMilliseconds() }), "index of a time in milliseconds");
        return Task.CompletedTask;
    }

    private static Task OlderDocumentsGoByField()
    {
        Expect.Equal("orders-v4-web-2026", FindName(Create("2026-09-30T23:59:59.999Z", "Web")), "index of September");
        Expect.Equal("orders-v4-north-west-2024", FindName(Create("2024-01-01T00:00:00Z", "north-west")), "index of a value with a hyphen");
        Expect.Equal("customer_type2", new IndexNamePattern("orders-{version}-{customer_type2}").DocumentFields.Single(), "field with an underscore and a number");
        return Task.CompletedTask;
    }

    private static Task UnclearDocumentsAreRefused()
    {
        Expect.That(Homes.Find(new JsonObject()).Problem!.Contains("createdAt"), "the missing time to be named");
        Expect.That(Homes.Find(new JsonObject { ["createdAt"] = "2025-01-01T00:00:00Z" }).Problem!.Contains("customer.kind"), "the missing field to be named");
        return Task.CompletedTask;
    }

    private static Task EachNameHasItsOwnVersions()
    {
        Expect.That(Aging.IsNewerVersion("orders-v5-2026-12", "orders-v4-2026-12"), "v5 to replace v4 of the same month");
        Expect.That(Aging.IsNewerVersion("orders-v5-web-2025", "orders-v4-web-2025"), "v5 to replace v4 of the same field and year");
        Expect.That(!Aging.IsNewerVersion("orders-v5-web-2025", "orders-v4-app-2025"), "another field value not to be replaced");
        Expect.That(!Aging.IsNewerVersion("orders-v5-web-2026", "orders-v4-2026-12"), "a month not to be replaced by a year");
        return Task.CompletedTask;
    }

    private static string FindName(JsonObject document) => Homes.Find(document) is { Home: { } home } ? home.NameFor("v4") : "none";

    private static JsonObject Create(string time, string kind) => new() { ["createdAt"] = time, ["customer"] = new JsonObject { ["kind"] = kind } };
}
