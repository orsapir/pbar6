using System.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Pbar6.Core.Problems;
using Pbar6.Hermetic.Commands.Looking;
using Pbar6.Kafka.Storing;
using Pbar6.Scripting.Commands.Choosing;
using Pbar6.Scripting.Commands.Permitting;
using Pbar6.Scripting.Commands.Running;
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
        new("in production, Claude Code can look, and a window asks the person when something changes", ClaudeOnlyLooksInProduction),
        new("in production, a person answers two questions before something changes", PersonAnswersTwice),
        new("a command that may delete asks a person first, everywhere", DeletingNeedsPerson),
        new("a window for the person takes over only words that are safe", WindowTakesOnlySafeWords),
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
        Expect.Equal(Started, await Start("run", isProduction: false, isClaude: true), "a run that Claude Code starts on load");
        Expect.Equal(Started, await Start("try", isProduction: true, isClaude: true), "a look that Claude Code takes in production");
        var window = new MadeUpWindow { CanOpen = true };
        var problem = await Expect.Throws<UserDecisionNeededException>(() => Start("run", isProduction: true, isClaude: true, window: window));
        Expect.Equal("orders-fix run --on prod1", string.Join(' ', window.Opened.Single()), "words that the window takes over");
        Expect.That(problem.Message.Contains("A new window opened on their screen, with 2 questions") && problem.Message.Contains("read window.txt"), $"who answers now, but it says: {problem.Message}");
        problem = await Expect.Throws<UserDecisionNeededException>(() => Start("run", isProduction: true, isClaude: true));
        Expect.That(problem.Message.Contains("'run'") && problem.Message.Contains("nothing was started") && problem.Message.Contains("terminal of their own"), $"what the person does without a window, but it says: {problem.Message}");
    }

    private static async Task PersonAnswersTwice()
    {
        var shown = new RecordedOutput();
        Expect.Equal(Started, await Start("run", isProduction: true, isClaude: false, [" prod1 ", "yes"], shown: shown), "a run after both answers");
        var text = string.Join('\n', shown.Lines);
        foreach (var part in new[] { "2 questions", "What: pbar orders-fix run --on prod1", "Where: orders-db is oracle-p1:1521/orders as app", "Where: search is https://search-p1:9200", "1 of 2", "2 of 2", "can't be undone" })
            Expect.That(text.Contains(part), $"'{part}' before it starts, but it says: {text}");
        Expect.That(!text.Contains("secret") && !text.Contains("only-read"), $"no password, and nothing that only reads, but it says: {text}");
        Expect.Equal(Started, await Start("run", isProduction: false, isClaude: false, []), "a run on load without a question");
        foreach (var answers in new string?[][] { ["", "YES"], ["yes", "yes"], ["prod2", "YES"], ["prod1", null], ["prod1", ""], ["prod1", "prod1"], ["pbar orders run --on prod1", "YES"] })
            Expect.That((await Expect.Throws<UserDecisionNeededException>(() => Start("run", isProduction: true, isClaude: false, answers))).Message.Contains("nothing was started"), $"no run after '{string.Join(", ", answers)}'");
    }

    private static async Task DeletingNeedsPerson()
    {
        foreach (var (isProduction, answers) in new (bool, string?[])[] { (false, ["DELETE"]), (true, ["prod1", "YES", "DELETE"]) })
        {
            Expect.Equal(Started, await Start("run", isProduction, isClaude: false, answers, mayDelete: true), "a run that may delete, after all answers");
            await Expect.Throws<UserDecisionNeededException>(() => Start("run", isProduction, isClaude: false, [.. answers[..^1], "yes"], mayDelete: true));
            await Expect.Throws<UserDecisionNeededException>(() => Start("run", isProduction, isClaude: true, mayDelete: true));
            await Expect.Throws<UserDecisionNeededException>(() => Start("run", isProduction, isClaude: false, mayDelete: true));
        }
        Expect.That(RetryCommandMayDelete("retry", "--may-delete") && !RetryCommandMayDelete("retry"), "only the word --may-delete to allow it");
        Expect.That(!CompareCommand.MayDelete(Words("compare", "a", "b", "--may-delete")) && CompareCommand.MayDelete(Words("compare", "a", "b", "--repair", "--may-delete")), "a comparison to delete only while it repairs");

        static bool RetryCommandMayDelete(params string[] words)
        {
            var services = new ServiceCollection();
            services.AddCommand<RetryCommand>();
            return services.Select(service => service.ImplementationInstance).OfType<CommandEntry>().Single().MayDelete(Words(words));
        }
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

    private static Task WindowTakesOnlySafeWords()
    {
        foreach (var words in new string[][] { ["orders-fix", "run", "--on", "prod1", "--from", "2026-12-01T14:30", "--until", "2026-12-08"], ["compare", "orders-v4-2026-12", "orders-v5-2026-12", "--index", "orders"], ["x", "accept", "--reason", "it is right, we looked"] })
            Expect.That(PersonWindow.CanTakeOver(words), $"a window for {string.Join(' ', words)}");
        foreach (var words in new string[][] { [], ["x", "run&calc"], ["x", "a|b"], ["x", "%PATH%"], ["x", "a\"b"], ["x", "a^b"], ["x", "a>b"], ["x", "a\nb"], ["x", ""] })
            Expect.That(!PersonWindow.CanTakeOver(words), $"no window for words that Windows could understand in another way: {string.Join(' ', words)}");
        return Task.CompletedTask;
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

    private static Task<int> Start(string command, bool isProduction, bool isClaude, string?[]? answers = null, bool isPagesOrPod = false, RecordedOutput? shown = null, bool mayDelete = false, MadeUpWindow? window = null)
    {
        var waiting = new Queue<string?>(answers ?? []);
        var sources = new Dictionary<string, DataSourceSettings>
        {
            ["orders-db"] = new() { Type = "oracle", Connection = "Data Source=//ORACLE-P1:1521/ORDERS;User Id=app;Password=secret" },
            ["search"] = new() { Type = "elasticsearch", Connection = "https://pbar:secret@search-p1:9200/?key=secret" },
            ["only-read"] = new() { Type = "oracle", Connection = "Data Source=other", ReadOnly = true },
        };
        var settings = new PlatformSettings { TaskStorage = "orders-db", DataSources = sources, IsProduction = isProduction };
        var starter = new CommandStarter(isClaude, isPagesOrPod, "prod1", ["orders-fix", command, "--on", "prod1"], answers is null ? null : () => waiting.TryDequeue(out var answer) ? answer : throw new TestFailedException("nobody should be asked here"));
        var provider = new ServiceCollection().AddSingleton(new PersonGate(settings, starter, window ?? new MadeUpWindow(), shown ?? new RecordedOutput())).BuildServiceProvider();
        CommandEntry[] entries = [new("run", "changes data", false, _ => true, _ => new Reports()) { MayDelete = _ => mayDelete }, new("try", "only looks", false, _ => false, _ => new Reports()), new("watch", "goes on", false, _ => false, _ => new Reports()) { GoesOnUntilStopped = _ => true }];
        return new CommandSelector(provider, entries, Words(command), new RecordedOutput()).Execute(CancellationToken.None);
    }

    private static CommandArguments Words(params string[] words) => new(words);

    private sealed class MadeUpWindow : IPersonWindow
    {
        public bool CanOpen { get; init; }

        public List<IReadOnlyList<string>> Opened { get; } = [];

        public bool TryOpen(IReadOnlyList<string> words)
        {
            if (CanOpen) Opened.Add(words);
            return CanOpen;
        }
    }

    private sealed class Reports : ICommand
    {
        public Task<int> Execute(CancellationToken cancellation) => Task.FromResult(Started);
    }
}
