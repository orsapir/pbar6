using Pbar6.Core.Databases.Targets;

namespace Pbar6.Laptop.Simulation.Memory;

public sealed class MemorySourceTarget(string name, MemoryRecords records, ITargetValueFormat valueFormat) : MemoryTarget(name, records, valueFormat), ISourceBoundTarget;
