using System.Globalization;
using Pbar6.Elasticsearch.Documents;
using Pbar6.Scripting.Computation;

namespace Pbar6.Scripting.Flows.Rules;

public static class JoinKey
{
    private static readonly JsonSerializerOptions QuestionFormat = new(JsonSerializerDefaults.Web);

    public static string? FromValue(object? value) => Convert.ToString(value, CultureInfo.InvariantCulture) is { Length: > 0 } text ? text : null;

    public static string? FromQuestion(object? question, IEnumerable<RuleField> fieldsOfThisScript) => question switch
    {
        null => null,
        JsonObject document => WithoutOwnFields(document, fieldsOfThisScript).ToJsonString(QuestionFormat),
        _ => JsonSerializer.Serialize(question, question.GetType(), QuestionFormat),
    };

    private static JsonObject WithoutOwnFields(JsonObject document, IEnumerable<RuleField> fieldsOfThisScript)
    {
        var question = (JsonObject)document.DeepClone();
        foreach (var field in fieldsOfThisScript) question.Remove(ElasticsearchValueFormat.Default.SerializerOptions.FindName(field.Property));
        return question;
    }
}
