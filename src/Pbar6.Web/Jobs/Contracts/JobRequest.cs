namespace Pbar6.Web.Jobs.Contracts;

public sealed record JobRequest(string Place, string? Script, string? Variant, string Command, IReadOnlyDictionary<string, IReadOnlyList<string>>? Inputs, IReadOnlyList<string>? Answers);
