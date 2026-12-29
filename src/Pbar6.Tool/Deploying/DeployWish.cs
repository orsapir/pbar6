using System.Text.RegularExpressions;
using Pbar6.Core.Execution.Safety;
using Pbar6.Core.Problems;
using Pbar6.Core.Runs;
using Pbar6.Scripting.Commands.Choosing.Dates;
using Pbar6.Scripting.Commands.Choosing;

namespace Pbar6.Tool.Deploying;

public sealed partial record DeployWish(string Script, IReadOnlyList<string> Words, CommandArguments Own)
{
    public const string PodsOption = "pods";
    public const string MostHoursOption = "most-hours";
    public const string FolderOption = "folder";
    public const string LinkOption = "link";
    public const string RunCommand = "run";
    public const string NameOption = "name";

    private const int UsualPodsOfRun = 2;
    private const int UsualHours = 24;

    private static readonly string[] OwnOptions = [PodsOption, MostHoursOption, FolderOption];

    public string Command => Words[0];

    public int Pods => AtLeastOne(PodsOption, Command == RunCommand ? UsualPodsOfRun : 1);

    public int MostHours => AtLeastOne(MostHoursOption, UsualHours);

    public bool IsOnlyLink => Own.Has(LinkOption);

    public string? Folder => Own.Find(FolderOption);

    public string? RunName => new CommandArguments(Words).Find(NameOption);

    public bool MayDelete => new CommandArguments(Words).Has(DeletePermission.Option);

    public bool GoesOn => Command == "watch" || (Command == "capture" && !new CommandArguments(Words).Has("once"));

    public bool GoesWholeWay => Command == RunCommand && new CommandArguments(Words).Has("full");

    public string Text => string.Join(' ', Words.Prepend(Script).Select(word => word.Contains(' ') ? $"\"{word}\"" : word));

    public static DeployWish Read(IReadOnlyList<string> words, string? textOfPipeline)
    {
        var (own, passedOn) = (new List<string> { "deploy" }, new List<string>());
        for (var position = 0; position < words.Count; position++)
        {
            var name = words[position].StartsWith("--", StringComparison.Ordinal) ? words[position][2..] : "";
            if (name == LinkOption) own.Add(words[position]);
            else if (OwnOptions.Contains(name)) own.AddRange([words[position], ++position < words.Count ? words[position] : throw new UserDecisionNeededException($"--{name} needs a value after it. Nothing was started.")]);
            else passedOn.Add(words[position]);
        }
        if (passedOn.Count == 0 && textOfPipeline is not null) return Read([.. WordOrQuotedText().Matches(textOfPipeline).Select(word => word.Value.Trim('"')), .. own.Skip(1)], null);
        if (passedOn.Count < 2 || passedOn.Take(2).Any(word => word.StartsWith('-'))) throw new UserDecisionNeededException("Put the word deploy in front of a whole command, such as: pbar deploy my-script run --on load --from 2026-12-01 --until 2026-12-02. Nothing was started.");
        return new DeployWish(passedOn[0], passedOn.Skip(1).ToList(), new CommandArguments(own));
    }

    public void EnsureHasTimeRange()
    {
        var words = new CommandArguments(Words);
        if (Command == RunCommand && (RunName is null || GoesWholeWay)) new RunRequest { MustHaveDates = true, TakesEverything = words.Has(CheckDates.EverythingOption), Window = TimeWindowChoice.Read(words) }.EnsureHasDates();
        if (Command is "check" or "diffs" or "watch") new CheckDates(words, TimeProvider.System).Choose();
    }

    private int AtLeastOne(string option, int usual) => Own.FindNumber(option) switch
    {
        null => usual,
        < 1 => throw new UserDecisionNeededException($"--{option} needs at least 1. Nothing was started."),
        var number => number.Value,
    };

    [GeneratedRegex("\"[^\"]*\"|[^\\s\"]+")]
    private static partial Regex WordOrQuotedText();
}
