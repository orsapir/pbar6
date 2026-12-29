using Pbar6.Core.Problems;
using Pbar6.Tool.Testing;
using Pbar6.Web.Commands.Catalog;
using Pbar6.Web.Scripts;

namespace Pbar6.Web.Commands;

public sealed class CommandCatalog
{
    public IReadOnlyList<CommandForm> Tool { get; } = ToolCommands.All;

    public IReadOnlyDictionary<ScriptKind, IReadOnlyList<CommandForm>> OfScripts { get; } = new Dictionary<ScriptKind, IReadOnlyList<CommandForm>>
    {
        [ScriptKind.Reflow] = ReflowCommands.All,
        [ScriptKind.Check] = CheckCommands.All,
        [ScriptKind.Store] = StoreCommands.All,
    };

    public IReadOnlyDictionary<ScriptKind, IReadOnlyList<WorkflowStep>> Workflows { get; } = Catalog.Workflows.All;

    public IReadOnlyList<TestStep> TestSteps => TestStep.All;

    public CommandForm Find(ScriptKind? kind, string name) =>
        (kind is { } known ? OfScripts[known] : Tool).FirstOrDefault(form => form.Name == name) ?? throw new UserDecisionNeededException($"There is no command '{name}' here.");
}
