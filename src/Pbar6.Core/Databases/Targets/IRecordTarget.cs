namespace Pbar6.Core.Databases.Targets;

public interface IRecordTarget : ITargetReader, ITargetWriter
{
    ITargetValueFormat ValueFormat { get; }
}
