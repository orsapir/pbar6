using System.Reflection;

namespace Pbar6.Scripting.Assembling;

public sealed record ScriptIdentity(string Name, string Version)
{
    private const char VariantSeparator = '@';

    public static string FindFolder(string name) => name.Split(VariantSeparator)[0];

    public static ScriptIdentity OfRunningProgram(string? variant)
    {
        var program = Assembly.GetEntryAssembly()!;
        var name = program.GetName().Name!;
        return new ScriptIdentity(variant is null ? name : $"{name}{VariantSeparator}{variant}", SourceFingerprint.Read(program.Location));
    }
}
