namespace Pbar6.Scripting.Commands.Choosing;

public sealed record CommandEntry(string Name, string Description, bool IsFallback, Func<IServiceProvider, ICommand> Create);
