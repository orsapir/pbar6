using Pbar6.Scripting.Configuration.Loading;

namespace Pbar6.Scripting.Commands.Permitting;

public sealed record CommandStarter(bool IsClaudeCode, bool IsPagesOrPod, string Place, IReadOnlyList<string> Words, Func<string?>? ReadAnswer)
{
    public const string PagesVariable = "PBAR6_STARTED_BY_PAGES";
    public const string MarkOfClaudeCode = "CLAUDECODE";

    private const string WordsVariable = "PBAR6_TYPED_WORDS";
    private const string MarkOfPod = "KUBERNETES_SERVICE_HOST";
    private const string UnknownPlace = "production";

    public static bool IsInPod => !string.IsNullOrEmpty(Environment.GetEnvironmentVariable(MarkOfPod));

    public static void RememberWords(IReadOnlyList<string> words) => Environment.SetEnvironmentVariable(WordsVariable, JsonSerializer.Serialize(words));

    public static CommandStarter Read(Func<string, string?> readVariable, bool canAnswer)
    {
        var words = readVariable(WordsVariable) is { Length: > 0 } text ? JsonSerializer.Deserialize<string[]>(text)! : [];
        return new(IsSet(MarkOfClaudeCode), IsSet(PagesVariable) || IsSet(MarkOfPod), readVariable(SettingsFiles.PlaceVariable) ?? UnknownPlace, words, canAnswer ? Console.ReadLine : null);

        bool IsSet(string name) => !string.IsNullOrEmpty(readVariable(name));
    }
}
