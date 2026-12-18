using System.Security.Cryptography;
using System.Text;
using Pbar6.Core.Scripts;

namespace Pbar6.Core.Databases.Structure;

public sealed class TargetStructures(ReflowScript script)
{
    public async Task<StructureState> Read(CancellationToken cancellation)
    {
        var states = await Task.WhenAll(script.Targets.OfType<IChangingStructure>().Select(target => target.ReadStructure(cancellation)));
        var fingerprint = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(string.Join('\n', states.Select(state => state.Fingerprint)))));
        return new StructureState(fingerprint, states.Select(state => state.RunningChange).FirstOrDefault(change => change is not null));
    }
}
