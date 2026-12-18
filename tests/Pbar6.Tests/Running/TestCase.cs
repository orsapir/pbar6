namespace Pbar6.Tests.Running;

public sealed record TestCase(string Name, Func<Task> Execute);
