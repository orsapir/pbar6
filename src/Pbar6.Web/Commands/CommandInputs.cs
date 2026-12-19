using Pbar6.Core.Problems;

namespace Pbar6.Web.Commands;

public sealed class CommandInputs(IReadOnlyDictionary<string, IReadOnlyList<string>>? values)
{
    private const string OptionPrefix = "--";

    public bool Has(string name) => Read(name).Count > 0;

    public IReadOnlyList<string> ToWords(CommandForm form)
    {
        foreach (var unknown in (values?.Keys ?? []).Except(form.Inputs.Select(input => input.Name))) throw new UserDecisionNeededException($"The command '{form.Name}' has no input '{unknown}'.");
        foreach (var missing in form.Inputs.Where(input => input.IsRequired && !Has(input.Name) && !(input.NotNeededWith is { } other && Has(other)))) throw new UserDecisionNeededException($"'{missing.Label}' is empty.");
        return [.. form.Inputs.Where(input => input.IsWord).SelectMany(input => ReadSafely(input)), .. form.Inputs.Where(input => !input.IsWord).SelectMany(ToOption)];
    }

    private IEnumerable<string> ToOption(CommandInput input) => input.Kind == InputKind.Switch
        ? Has(input.Name) ? [OptionPrefix + input.Name] : []
        : ReadSafely(input).SelectMany(value => (string[])[OptionPrefix + input.Name, value]);

    private IEnumerable<string> ReadSafely(CommandInput input)
    {
        var given = Read(input.Name);
        if (given.Count > 1 && input.Kind != InputKind.List) throw new UserDecisionNeededException($"'{input.Label}' takes one value.");
        foreach (var value in given)
        {
            if (value.StartsWith(OptionPrefix, StringComparison.Ordinal)) throw new UserDecisionNeededException($"'{input.Label}' can't start with {OptionPrefix}.");
            if (input.Kind == InputKind.Time && !value.All(char.IsAsciiDigit)) throw new UserDecisionNeededException($"'{input.Label}' needs a time in milliseconds, but it is '{value}'.");
            if (input.Kind == InputKind.Number && !int.TryParse(value, out _)) throw new UserDecisionNeededException($"'{input.Label}' needs a number, but it is '{value}'.");
        }
        return given;
    }

    private IReadOnlyList<string> Read(string name) => (values?.GetValueOrDefault(name) ?? []).Select(value => value.Trim()).Where(value => value.Length > 0).ToList();
}
