using Pbar6.Scripting.Configuration.Loading;

namespace Pbar6.Scripting.Commands.Permitting;

public sealed record CommandStarter(bool IsClaudeCode, bool IsPagesOrPod, string Place, Func<string?>? ReadAnswer)
{
    public const string PagesVariable = "PBAR6_STARTED_BY_PAGES";

    private const string MarkOfClaudeCode = "CLAUDECODE";
    private const string MarkOfPod = "KUBERNETES_SERVICE_HOST";
    private const string UnknownPlace = "production";

    public static CommandStarter Read(Func<string, string?> readVariable, bool canAnswer)
    {
        return new(IsSet(MarkOfClaudeCode), IsSet(PagesVariable) || IsSet(MarkOfPod), readVariable(SettingsFiles.PlaceVariable) ?? UnknownPlace, canAnswer ? Console.ReadLine : null);

        bool IsSet(string name) => !string.IsNullOrEmpty(readVariable(name));
    }
}
