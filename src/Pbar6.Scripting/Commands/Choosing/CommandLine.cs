using Pbar6.Scripting.Flows;
using Pbar6.Scripting.Hosting;

namespace Pbar6.Scripting.Commands.Choosing;

public static class CommandLine
{
    public static Task<int> Run<TRow>(FlowDefinition<TRow> definition, string[] words) where TRow : class => CommandHost.Run(words, services => services.AddScript(definition));
}
