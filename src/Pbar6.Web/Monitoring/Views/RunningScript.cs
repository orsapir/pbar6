namespace Pbar6.Web.Monitoring.Views;

public sealed record RunningScript(string Script, string? Variant, IReadOnlyList<string> Replacements)
{
    private const char VariantSeparator = '@';
    private const char PartSeparator = '+';
    private const char ReplacementMark = '=';

    public IEnumerable<string> Words => [.. Variant is null ? [] : (string[])["--variant", Variant], .. Replacements.SelectMany(replacement => (string[])["--use", replacement])];

    public static RunningScript Parse(string scriptName)
    {
        if (scriptName.Split(VariantSeparator, 2) is not [var script, var choice]) return new RunningScript(scriptName, null, []);
        var parts = choice.Split(PartSeparator);
        return new RunningScript(script, parts.FirstOrDefault(part => !part.Contains(ReplacementMark)), parts.Where(part => part.Contains(ReplacementMark)).ToList());
    }
}
