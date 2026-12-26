using System.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Pbar6.Core.Problems;
using Pbar6.Hermetic.Commands.Looking;
using Pbar6.Kafka.Storing;
using Pbar6.Scripting.Commands.Choosing;
using Pbar6.Scripting.Commands.Permitting;
using Pbar6.Scripting.Configuration;
using Pbar6.Scripting.Configuration.Data;
using Pbar6.Scripting.Hosting;
using Pbar6.Tests.Running;
using Pbar6.Tests.World;
using Pbar6.Tool.Commands.Data;
using Pbar6.Web.Jobs.Running;

namespace Pbar6.Tests.Suites.Commands;

public static class PersonTests
{
    private const int Started = 77;

    public static IReadOnlyList<TestCase> All { get; } =
    [
        new("the commands that change data or take the way back away need a person in production", ChangingCommandsNeedPerson),
        new("in production, Claude Code can look but not change anything", ClaudeOnlyLooksInProduction),
        new("in production, a person types the name of the place before something changes", PersonTypesPlace),
        new("in production, only the pages and OpenShift start something without a terminal", OnlyPagesAndPodsNeedNoTerminal),
        new("a command that Claude Code started is recognized", ClaudeIsRecognized),
        new("a command that goes on until it is stopped says so, and Claude Code can't start it", EndlessCommandsAreForPeople),
    ];

    private static Task ChangingCommandsNeedPerson()
    {
        var services = new ServiceCollection();
        services.AddScript(TestWorld.FillCountry());
        var needPerson = services.Where(service => service.ServiceType == typeof(CommandEntry)).Select(service => (CommandEntry)service.ImplementationInstance!).Where(entry => entry.NeedsPersonInProduction(Words(entry.Name)));
        Expect.Equal("accept continue forget retry run undo update", string.Join(' ', needPerson.Select(entry => entry.Name).Order()), "commands of a script that need a person");
        Expect.That(CompareCommand.NeedsPersonInProduction(Words("compare", "a", "b", "--repair")) && InitCommand.NeedsPersonInProduction(Words("init", "--create")), "a repair of an index and new tables to need a person");
        Expect.That(!CompareCommand.NeedsPersonInProduction(Words("compare", "a", "b")) && !InitCommand.NeedsPersonInProduction(Words("init")), "looking to need nobody");
        return Task.CompletedTask;
    }

    private static async Task ClaudeOnlyLooksInProduction()
    {
        Expect.Equal(Started, await Start("run", isProduction: true, isClaude: false, () => "prod1"), "a run that a person starts in production");
        Expect.Equal(Started, await Start("run", isProduction: false, isClaude: true), "a run that Claude Code starts on load");
        Expect.Equal(Started, await Start("try", isProduction: true, isClaude: true), "a look that Claude Code takes in production");
        var problem = await Expect.Throws<UserDecisionNeededException>(() => Start("run", isProduction: true, isClaude: true));
        Expect.That(problem.Message.Contains("'run'") && problem.Message.Contains("Only a person"), $"who may start it, but it says: {problem.Message}");
    }

    private static async Task PersonTypesPlace()
    {
        Expect.Equal(Started, await Start("run", isProduction: true, isClaude: false, () => " prod1 "), "a run after the right name");
        Expect.Equal(Started, await Start("run", isProduction: false, isClaude: false, () => throw new TestFailedException("nobody should be asked on load")), "a run on load");
        foreach (var answer in new[] { "", "yes", "prod2", "pbar orders run --on prod1", null })
            Expect.That((await Expect.Throws<UserDecisionNeededException>(() => Start("run", isProduction: true, isClaude: false, () => answer))).Message.Contains("nothing was started"), $"no run after '{answer}'");
    }

    private static async Task OnlyPagesAndPodsNeedNoTerminal()
    {
        Expect.Equal(Started, await Start("run", isProduction: true, isClaude: false, isPagesOrPod: true), "a run that the pages or a pod start in production");
        Expect.Equal(Started, await Start("run", isProduction: false, isClaude: false), "a run without a terminal on load");
        var problem = await Expect.Throws<UserDecisionNeededException>(() => Start("run", isProduction: true, isClaude: false));
        Expect.That(problem.Message.Contains("'run' was not started") && problem.Message.Contains("PowerShell"), $"how to start it, but it says: {problem.Message}");
        await Expect.Throws<UserDecisionNeededException>(() => Start("run", isProduction: true, isClaude: true, isPagesOrPod: true));

        var start = new ProcessStartInfo("dotnet", "--version");
        await ProcessWatcher.Watch(start, "prod1", LoggingSettings.PlainFormat, (_, _) => { }, CancellationToken.None);
        Expect.That(CommandStarter.Read(name => name == "CLAUDECODE" ? null : start.Environment.TryGetValue(name, out var value) ? value : null, false).IsPagesOrPod, "a command of the pages to be recognized");
        Expect.That(CommandStarter.Read(name => name == "KUBERNETES_SERVICE_HOST" ? "10.0.0.1" : null, false).IsPagesOrPod, "a command in a pod to be recognized");
        Expect.That(!CommandStarter.Read(_ => null, false).IsPagesOrPod, "nothing else to be taken for the pages");
    }

    private static async Task EndlessCommandsAreForPeople()
    {
        Expect.That(WatchCommand.GoesOnUntilStopped(Words("watch")) && CaptureCommand.GoesOnUntilStopped(Words("capture")), "watch and capture to go on");
        Expect.That(!CaptureCommand.GoesOnUntilStopped(Words("capture", "--once")), "capture --once to end");
        var services = new ServiceCollection();
        services.AddCommand<WatchCommand>();
        Expect.That(services.Select(service => service.ImplementationInstance).OfType<CommandEntry>().Single().GoesOnUntilStopped(Words("watch")), "the list of commands to know it");
        foreach (var isProduction in new[] { false, true })
        {
            var shown = new RecordedOutput();
            Expect.Equal(Started, await Start("watch", isProduction, isClaude: false, shown: shown), "a person who starts it");
            Expect.That(shown.Lines.Any(line => line.Contains("until you stop it with Ctrl+C")), "a line that says how to stop it");
            Expect.Equal(Started, await Start("watch", isProduction, isClaude: false, isPagesOrPod: true), "a pod that starts it");
            var problem = await Expect.Throws<UserDecisionNeededException>(() => Start("watch", isProduction, isClaude: true));
            Expect.That(problem.Message.Contains("Nothing was started") && problem.Message.Contains("'check'"), $"what to do instead, but it says: {problem.Message}");
        }
    }

    private static Task ClaudeIsRecognized()
    {
        Expect.That(CommandStarter.Read(name => name == "CLAUDECODE" ? "1" : null, true).IsClaudeCode, "Claude Code to be recognized");
        Expect.That(!CommandStarter.Read(_ => null, true).IsClaudeCode && !CommandStarter.Read(_ => "", true).IsClaudeCode, "a person to be recognized");
        Expect.Equal("prod1", CommandStarter.Read(name => name == "PBAR6_PLACE" ? "prod1" : null, true).Place, "name of the place");
        Expect.That(CommandStarter.Read(_ => null, false).ReadAnswer is null, "nobody to be asked without a terminal");
        return Task.CompletedTask;
    }

    private static Task<int> Start(string command, bool isProduction, bool isClaude, Func<string?>? answer = null, bool isPagesOrPod = false, RecordedOutput? shown = null)
    {
        var settings = new PlatformSettings { TaskStorage = "tasks", DataSources = new Dictionary<string, DataSourceSettings>(), IsProduction = isProduction };
        var provider = new ServiceCollection().AddSingleton(new PersonGate(settings, new CommandStarter(isClaude, isPagesOrPod, "prod1", answer), shown ?? new RecordedOutput())).BuildServiceProvider();
        CommandEntry[] entries = [new("run", "changes data", false, _ => true, _ => new Reports()), new("try", "only looks", false, _ => false, _ => new Reports()), new("watch", "goes on", false, _ => false, _ => new Reports()) { GoesOnUntilStopped = _ => true }];
        return new CommandSelector(provider, entries, Words(command), new RecordedOutput()).Execute(CancellationToken.None);
    }

    private static CommandArguments Words(params string[] words) => new(words);

    private sealed class Reports : ICommand
    {
        public Task<int> Execute(CancellationToken cancellation) => Task.FromResult(Started);
    }
}
