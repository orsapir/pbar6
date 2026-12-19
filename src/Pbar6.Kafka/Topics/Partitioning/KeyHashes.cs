using System.Buffers.Binary;
using System.Text;

namespace Pbar6.Kafka.Topics.Partitioning;

public static class KeyHashes
{
    private const uint ReversedCrcPolynomial = 0xEDB88320;
    private const uint MurmurSeed = 0x9747b28c;
    private const uint MurmurFactor = 0x5bd1e995;
    private const int MurmurShift = 24;

    public static int FindCrc32Partition(string key, int partitionCount) => (int)(HashWithCrc32(Encoding.UTF8.GetBytes(key)) % (uint)partitionCount);

    public static int FindMurmur2Partition(string key, int partitionCount) => (int)((HashWithMurmur2(Encoding.UTF8.GetBytes(key)) & 0x7fffffff) % (uint)partitionCount);

    private static uint HashWithCrc32(ReadOnlySpan<byte> bytes)
    {
        var hash = uint.MaxValue;
        foreach (var value in bytes)
        {
            hash ^= value;
            for (var bit = 0; bit < 8; bit++) hash = (hash & 1) == 0 ? hash >> 1 : (hash >> 1) ^ ReversedCrcPolynomial;
        }
        return ~hash;
    }

    private static uint HashWithMurmur2(ReadOnlySpan<byte> bytes)
    {
        var hash = MurmurSeed ^ (uint)bytes.Length;
        for (; bytes.Length >= sizeof(uint); bytes = bytes[sizeof(uint)..])
        {
            var part = BinaryPrimitives.ReadUInt32LittleEndian(bytes) * MurmurFactor;
            hash = (hash * MurmurFactor) ^ ((part ^ (part >> MurmurShift)) * MurmurFactor);
        }
        if (bytes.Length > 0)
        {
            for (var position = bytes.Length - 1; position >= 0; position--) hash ^= (uint)bytes[position] << (8 * position);
            hash *= MurmurFactor;
        }
        hash = (hash ^ (hash >> 13)) * MurmurFactor;
        return hash ^ (hash >> 15);
    }
}
