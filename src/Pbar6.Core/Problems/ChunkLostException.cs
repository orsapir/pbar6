namespace Pbar6.Core.Problems;

public sealed class ChunkLostException(long chunkNumber) : Exception($"Chunk {chunkNumber} belongs to another worker now.");
