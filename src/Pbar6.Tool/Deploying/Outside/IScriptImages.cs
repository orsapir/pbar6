using Pbar6.Tool.Repository;

namespace Pbar6.Tool.Deploying.Outside;

public interface IScriptImages
{
    Task<string> Build(ScriptFolder script, bool mustBeMerged, CancellationToken cancellation);
}
