namespace Pbar6.Core.Databases.Structure;

public interface IChangingStructure
{
    Task<StructureState> ReadStructure(CancellationToken cancellation);
}
