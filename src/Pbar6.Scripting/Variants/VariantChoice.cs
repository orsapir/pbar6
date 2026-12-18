using Pbar6.Core.Problems;
using Pbar6.Scripting.Commands.Choosing;
using Pbar6.Scripting.DataSources;

namespace Pbar6.Scripting.Variants;

public sealed record VariantChoice(string? Name, SourceNames Names)
{
    private const string VariantOption = "variant";
    private const string ReplacementOption = "use";

    public static VariantChoice Read(CommandArguments arguments, ScriptDescription? script)
    {
        var replacements = new Dictionary<string, string>();
        var variant = arguments.Find(VariantOption);
        if (variant is not null)
            foreach (var (name, replacement) in FindVariant(variant, script)) replacements[name] = replacement;
        var direct = arguments.FindAll(ReplacementOption);
        foreach (var text in direct)
        {
            if (text.Split('=', 2) is not [{ Length: > 0 } name, { Length: > 0 } replacement]) throw new UserDecisionNeededException($"'--{ReplacementOption} {text}' must look like --{ReplacementOption} orders-db=archive-db");
            replacements[name] = replacement;
        }
        var parts = direct.Order(StringComparer.Ordinal).Prepend(variant).OfType<string>().ToList();
        return new VariantChoice(parts.Count == 0 ? null : string.Join('+', parts), new SourceNames(replacements));
    }

    private static IReadOnlyDictionary<string, string> FindVariant(string variant, ScriptDescription? script) =>
        script?.Variants?.GetValueOrDefault(variant)
        ?? throw new UserDecisionNeededException($"This script has no variant '{variant}'. {ScriptDescription.FileName} has: {string.Join(", ", script?.Variants?.Keys ?? [])}.");
}
