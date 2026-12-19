using Pbar6.Core.Databases.Fields;
using Pbar6.Core.Databases.Fields.Inspecting;

namespace Pbar6.Kafka.Topics.Looking;

public static class MessageFields
{
    public static IReadOnlyList<FieldConcern> Compare(IReadOnlyList<JsonObject> newest, IReadOnlyList<UsedField> fields)
    {
        if (newest.Count == 0) return [new FieldConcern("every field", Concern.WorthALook, "the topic has no messages to compare with")];
        var sent = fields.Select(field => field.Name).ToHashSet();
        var known = newest.SelectMany(body => body.Select(field => field.Key)).ToHashSet();
        var inEveryMessage = known.Where(name => newest.All(body => body.ContainsKey(name)));
        return
        [
            .. inEveryMessage.Where(name => !sent.Contains(name)).Select(name => new FieldConcern(name, Concern.ProbablyWrong, "every message has it, but the script does not send it")),
            .. sent.Where(name => !known.Contains(name)).Select(name => new FieldConcern(name, Concern.WorthALook, "new in this topic")),
        ];
    }
}
