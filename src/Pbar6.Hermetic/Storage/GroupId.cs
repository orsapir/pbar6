using System.Security.Cryptography;
using System.Text;

namespace Pbar6.Hermetic.Storage;

public static class GroupId
{
    private const int Length = 8;

    public static string Create(string step, string field, string pattern) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"{step}\n{field}\n{pattern}")))[..Length].ToLowerInvariant();
}
