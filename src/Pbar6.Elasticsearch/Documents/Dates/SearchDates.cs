using Pbar6.Core.Problems;
using Pbar6.Core.Records.Reading;
using Pbar6.Elasticsearch.Schemas;

namespace Pbar6.Elasticsearch.Documents.Dates;

public sealed record SearchDates(string? Field, TimeWindow Window)
{
    private const string Milliseconds = "epoch_millis";

    public static readonly SearchDates Everything = new(null, TimeWindow.Everything);

    public SearchDates During(string index, TimeWindow window) => Field is not null || window.IsEverything
        ? this with { Window = window }
        : throw new UserDecisionNeededException($"Nothing says which field of {index} holds the date. Set 'dateField' for this index in the settings, or add .DateField(document => document.SomeDate) to the script.");

    public JsonObject? ToQuery(IndexSchemas schemas)
    {
        if (Window.IsEverything) return null;
        var limits = new JsonObject { ["format"] = Milliseconds };
        if (Window.From is { } from) limits["gte"] = from.ToUnixTimeMilliseconds();
        if (Window.Until is { } until) limits["lt"] = until.ToUnixTimeMilliseconds();
        var ranges = schemas.ListStoredNames(Field!).Select(name => (JsonNode)new JsonObject { ["range"] = new JsonObject { [name] = limits.DeepClone() } });
        return new JsonObject { ["bool"] = new JsonObject { ["should"] = new JsonArray([.. ranges]), ["minimum_should_match"] = 1 } };
    }
}
