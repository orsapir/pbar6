using System.Globalization;
using Pbar6.Elasticsearch.Schemas;

namespace Pbar6.Elasticsearch.Naming;

public sealed class DocumentHomeFinder(IndexNaming naming, string? dateField, TimeProvider clock)
{
    public (DocumentHome? Home, string? Problem) Find(JsonObject document)
    {
        var time = dateField is null ? null : ReadTime(FieldPath.Read(document, dateField));
        if (dateField is not null && time is null) return (null, $"it has no {dateField}, which decides its index");
        if (naming.Rules.FirstOrDefault(rule => rule.LastMonths is not { } months || time >= StartOfLastMonths(months)) is not { } fitting) return (null, $"no entry of 'names' is for a document of {time:yyyy-MM}");
        var values = fitting.Pattern.DocumentFields.ToDictionary(field => field, field => ToNamePart(FieldPath.Read(document, field)));
        return values.FirstOrDefault(value => value.Value.Length == 0) is { Key: { } missing }
            ? (null, $"it has no {missing}, which is part of the name of its index")
            : (new DocumentHome(fitting.Pattern, time, values), null);
    }

    private DateTime StartOfLastMonths(int months)
    {
        var now = clock.GetUtcNow();
        return new DateTime(now.Year, now.Month, 1, 0, 0, 0, DateTimeKind.Utc).AddMonths(1 - months);
    }

    private static DateTime? ReadTime(JsonNode? value) => value?.GetValueKind() switch
    {
        JsonValueKind.Number => DateTimeOffset.FromUnixTimeMilliseconds(value.GetValue<long>()).UtcDateTime,
        JsonValueKind.String when DateTimeOffset.TryParse(value.GetValue<string>(), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var time) => time.UtcDateTime,
        _ => null,
    };

    private static string ToNamePart(JsonNode? value) => (value?.ToString() ?? "").ToLowerInvariant();
}
