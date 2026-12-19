namespace Pbar6.Web.Jobs.Running;

public sealed record JobProgram(string? ProjectPath, IReadOnlyList<string> Words, string Place);
