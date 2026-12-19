namespace Pbar6.Core.Databases.Messages;

public sealed record OutgoingMessage(string Id, JsonObject Body);
