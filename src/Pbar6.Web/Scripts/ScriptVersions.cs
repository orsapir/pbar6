using Pbar6.Core.Problems;
using Pbar6.Tool.Repository;
using Pbar6.Tool.Repository.Programs;

namespace Pbar6.Web.Scripts;

public sealed class ScriptVersions(ScriptCatalog catalog, IProgramSource programs)
{
    public string? Find(string script)
    {
        if (programs is not PublishedPrograms published) return null;
        try
        {
            return published.FindVersion(catalog.Get(script).ProjectPath);
        }
        catch (UserDecisionNeededException)
        {
            return null;
        }
    }
}
