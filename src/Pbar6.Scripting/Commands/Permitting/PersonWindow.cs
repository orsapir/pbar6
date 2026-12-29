using System.ComponentModel;
using System.Diagnostics;
using System.Text.RegularExpressions;
using Pbar6.Scripting.Configuration.Loading;

namespace Pbar6.Scripting.Commands.Permitting;

public sealed partial class PersonWindow : IPersonWindow
{
    public const string Variable = "PBAR6_OWN_WINDOW";
    public const string TextFile = "window.txt";

    private const string Program = "pbar.cmd";

    public static bool CanTakeOver(IReadOnlyList<string> words) => words.Count > 0 && words.All(word => SafeWord().IsMatch(word));

    public bool TryOpen(IReadOnlyList<string> words)
    {
        if (!OperatingSystem.IsWindows() || !Environment.UserInteractive || !CanTakeOver(words) || SettingsFiles.FindRoot() is not { } folder) return false;
        var textFile = Path.Combine(folder, TextFile);
        File.WriteAllText(textFile, "");
        Environment.SetEnvironmentVariable(CommandStarter.MarkOfClaudeCode, null);
        Environment.SetEnvironmentVariable(Variable, textFile);
        try
        {
            using var process = Process.Start(new ProcessStartInfo(Path.Combine(folder, Program), words) { UseShellExecute = true, WorkingDirectory = folder });
            return process is not null;
        }
        catch (Win32Exception)
        {
            return false;
        }
    }

    [GeneratedRegex(@"^[\w .,:;/\\=@+-]+$")]
    private static partial Regex SafeWord();
}
