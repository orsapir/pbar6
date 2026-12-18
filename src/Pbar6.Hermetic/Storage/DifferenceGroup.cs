namespace Pbar6.Hermetic.Storage;

public sealed record DifferenceGroup(string Id, string Step, string Field, string Pattern, long Records, DateTimeOffset Since, string ExampleId, string ExampleLeft, string ExampleRight, string? ProposedVerdict, string? ProposedReason);
