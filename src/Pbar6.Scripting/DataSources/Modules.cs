using System.Reflection;

namespace Pbar6.Scripting.DataSources;

public static class Modules
{
    private const string ProgramFiles = "TRUSTED_PLATFORM_ASSEMBLIES";
    private const string ModulePrefix = "Pbar6.";

    public static IEnumerable<TModule> FindAll<TModule>() where TModule : class =>
        from file in ((string)AppContext.GetData(ProgramFiles)!).Split(Path.PathSeparator)
        let name = Path.GetFileNameWithoutExtension(file)
        where name.StartsWith(ModulePrefix, StringComparison.Ordinal)
        orderby name
        from type in Assembly.Load(new AssemblyName(name)).GetExportedTypes()
        where type is { IsClass: true, IsAbstract: false } && type.IsAssignableTo(typeof(TModule))
        select (TModule)Activator.CreateInstance(type)!;
}
