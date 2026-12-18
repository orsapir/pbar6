using System.Globalization;
using Pbar6.Core.Problems;

namespace Pbar6.Scripting.Commands.Choosing;

public sealed class CommandArguments(IReadOnlyList<string> words)
{
    private const string OptionPrefix = "--";

    private readonly IReadOnlyList<string> leadingWords = words.TakeWhile(word => !word.StartsWith(OptionPrefix, StringComparison.Ordinal)).ToList();

    public string? CommandName => leadingWords.Count == 0 ? null : leadingWords[0];

    public IReadOnlyList<string> AllAfterCommand => words.Skip(1).ToList();

    public string? FindWord(int positionAfterCommand) => leadingWords.ElementAtOrDefault(positionAfterCommand + 1);

    public string RequireWord(int positionAfterCommand, string meaning) => FindWord(positionAfterCommand) ?? throw new UserDecisionNeededException($"This command needs {meaning}.");

    public bool Has(string option) => words.Contains(OptionPrefix + option);

    public string? Find(string option) => FindAll(option).FirstOrDefault();

    public IReadOnlyList<string> FindAll(string option) => words.Zip(words.Skip(1)).Where(pair => pair.First == OptionPrefix + option).Select(pair => pair.Second).ToList();

    public string Require(string option) => Find(option) ?? throw new UserDecisionNeededException($"This command needs {OptionPrefix}{option}.");

    public int? FindNumber(string option) => Find(option) switch
    {
        null => null,
        var text when int.TryParse(text, NumberStyles.AllowThousands, CultureInfo.InvariantCulture, out var number) => number,
        var text => throw new UserDecisionNeededException($"{OptionPrefix}{option} needs a number, but it is '{text}'."),
    };
}
