using System.Reflection;
using Microsoft.Extensions.DependencyInjection;
using Pbar6.Core.Problems;
using Pbar6.Hermetic.Commands.Looking;
using Pbar6.Kafka.Storing;
using Pbar6.Laptop.Simulation;
using Pbar6.Scripting.Commands.Choosing;
using Pbar6.Scripting.Commands.Finishing;
using Pbar6.Scripting.Commands.Running;
using Pbar6.Scripting.Hosting;
using Pbar6.Tests.Running;
using Pbar6.Tests.World;
using Pbar6.Tool.Commands.Deploying;
using Pbar6.Tool.Commands.Scripts;
using Pbar6.Web.Commands;
using Pbar6.Web.Scripts;

namespace Pbar6.Tests.Suites.Web;

public static class CommandFormTests
{
    private static readonly CommandCatalog Catalog = new();

    public static IReadOnlyList<TestCase> All { get; } =
    [
        new("every command has a form on the web pages", EveryCommandHasForm),
        new("a form becomes the words that somebody would type", FormsBecomeWords),
        new("the forms ask for the time range of a comparison", ComparisonsNeedTimeRange),
        new("a value can't become another option", ValuesStayValues),
        new("the pages know what changes data", EffectsAreKnown),
        new("the pages ask in production for the same commands as the command line", SameCommandsAsk),
    ];

    private static Task EveryCommandHasForm()
    {
        ExpectForms("the tool", Catalog.Tool, [typeof(ListCommand).Assembly], [UiCommand.Name, DeployCommand.Name, RunScriptCommand.Name]);
        ExpectForms("a reflow", Catalog.OfScripts[ScriptKind.Reflow], [typeof(RunCommand).Assembly, typeof(SimulateCommand).Assembly], [UndoCommand.Name, ForgetCommand.Name]);
        ExpectForms("a check", Catalog.OfScripts[ScriptKind.Check], [typeof(TraceCommand).Assembly], []);
        ExpectForms("a message store", Catalog.OfScripts[ScriptKind.Store], [typeof(CaptureCommand).Assembly], []);
        return Task.CompletedTask;
    }

    private static Task FormsBecomeWords()
    {
        Expect.Equal("orders-v4 orders-v5 --index orders --repair", Write(null, "compare", new() { ["old"] = ["orders-v4"], ["next"] = [" orders-v5 "], ["index"] = ["orders"], ["repair"] = ["yes"] }), "words of compare");
        Expect.Equal("--records 5 --id 1 --id 2", Write(ScriptKind.Reflow, "try", new() { ["id"] = ["1", "", "2"], ["records"] = ["5"] }), "words of try");
        return Task.CompletedTask;
    }

    private static async Task ComparisonsNeedTimeRange()
    {
        foreach (var command in new[] { "check", "diffs", "watch" })
        {
            var problem = await Expect.Throws<UserDecisionNeededException>(() => Task.FromResult(Write(ScriptKind.Check, command, [])));
            Expect.That(problem.Message.Contains("is empty"), $"{command} to ask for a time range, but it says: {problem.Message}");
            Expect.Equal("--everything", Write(ScriptKind.Check, command, new() { ["everything"] = ["yes"] }), $"words of {command} for everything");
        }
        Expect.Equal("--from 1 --until 2 --json", Write(ScriptKind.Check, "diffs", new() { ["from"] = ["1"], ["until"] = ["2"], ["json"] = ["yes"] }), "words of diffs for some dates");
        Expect.Equal("--minutes 5 --last-hours 24", Write(ScriptKind.Check, "watch", new() { ["minutes"] = ["5"], ["last-hours"] = ["24"] }), "words of watch");
    }

    private static async Task ValuesStayValues()
    {
        await ExpectRefusal("run", new() { ["name"] = ["--without-small-run"] }, "can't start with --");
        await ExpectRefusal("run", new() { ["first"] = ["many"], ["name"] = ["one"] }, "needs a number");
        await ExpectRefusal("run", new() { ["from"] = ["1"] }, "'Until' is empty");
        await ExpectRefusal("run", new() { ["on"] = ["prod"] }, "has no input 'on'");
        await ExpectRefusal("run", new() { ["name"] = ["one", "two"] }, "takes one value");
        await ExpectRefusal("accept", [], "is empty");
    }

    private static Task EffectsAreKnown()
    {
        string[] changing = ["run", "continue", "retry", "update"];
        var found = Catalog.OfScripts[ScriptKind.Reflow].Where(form => form.Effect == CommandEffect.YourData).Select(form => form.Name);
        Expect.That(found.ToHashSet().SetEquals(changing), $"{string.Join(", ", changing)} to change data, but it is {string.Join(", ", found)}");
        var compare = Catalog.Find(null, "compare");
        Expect.Equal(CommandEffect.Nothing, compare.FindEffect(new CommandInputs(null)), "effect of comparing");
        Expect.Equal(CommandEffect.YourData, compare.FindEffect(Give(new() { ["repair"] = ["yes"] })), "effect of repairing");
        return Task.CompletedTask;
    }

    private static Task SameCommandsAsk()
    {
        var services = new ServiceCollection();
        services.AddScript(TestWorld.FillCountry());
        var asking = services.Select(service => service.ImplementationInstance).OfType<CommandEntry>().Where(entry => entry.NeedsPersonInProduction(new CommandArguments([entry.Name]))).Select(entry => entry.Name).Except([UndoCommand.Name, ForgetCommand.Name]);
        var forms = Catalog.OfScripts[ScriptKind.Reflow];
        Expect.Equal(string.Join(' ', asking.Order()), string.Join(' ', forms.Where(form => form.AsksInProduction(new CommandInputs(null))).Select(form => form.Name).Order()), "commands of a script that ask in production");
        var (compare, init) = (Catalog.Find(null, "compare"), Catalog.Find(null, "init"));
        Expect.That(compare.AsksInProduction(Give(new() { ["repair"] = ["yes"] })) && !compare.AsksInProduction(new CommandInputs(null)), "a repair to ask, and a comparison not to");
        Expect.That(init.AsksInProduction(Give(new() { ["create"] = ["yes"] })) && !init.AsksInProduction(new CommandInputs(null)), "new tables to ask, and a look not to");
        return Task.CompletedTask;
    }

    private static void ExpectForms(string owner, IReadOnlyList<CommandForm> forms, IReadOnlyList<Assembly> assemblies, IReadOnlyList<string> withoutForm)
    {
        var commands = assemblies.SelectMany(assembly => assembly.GetTypes()).Where(type => type.IsClass && typeof(INamedCommand).IsAssignableFrom(type))
            .Select(type => (string)type.GetProperty(nameof(INamedCommand.Name), BindingFlags.Public | BindingFlags.Static)!.GetValue(null)!).Except(withoutForm).ToList();
        var missing = commands.Except(forms.Select(form => form.Name)).ToList();
        Expect.That(missing.Count == 0, $"a form for the commands of {owner} in src/Pbar6.Web/Commands/Catalog: {string.Join(", ", missing)}");
    }

    private static async Task ExpectRefusal(string command, Dictionary<string, IReadOnlyList<string>> values, string reason)
    {
        var problem = await Expect.Throws<UserDecisionNeededException>(() => Task.FromResult(Write(ScriptKind.Reflow, command, values)));
        Expect.That(problem.Message.Contains(reason), $"'{reason}', but it says: {problem.Message}");
    }

    private static string Write(ScriptKind? kind, string command, Dictionary<string, IReadOnlyList<string>> values) => string.Join(' ', Give(values).ToWords(Catalog.Find(kind, command)));

    private static CommandInputs Give(Dictionary<string, IReadOnlyList<string>> values) => new(values);
}
