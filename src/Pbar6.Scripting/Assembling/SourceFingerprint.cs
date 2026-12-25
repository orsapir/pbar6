using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Security.Cryptography;
using System.Text;

namespace Pbar6.Scripting.Assembling;

public static class SourceFingerprint
{
    private const string SourcePrefix = "source/";
    private const int FingerprintLength = 32;

    public static string Read(string programPath)
    {
        using var program = new PEReader(File.OpenRead(programPath));
        var metadata = program.GetMetadataReader();
        var sources = ReadSources(program, metadata).OrderBy(source => source.Name, StringComparer.Ordinal).ToList();
        return sources.Count == 0 ? metadata.GetGuid(metadata.GetModuleDefinition().Mvid).ToString("N") : Compute(sources);
    }

    public static string Compute(IEnumerable<(string Name, string Text)> sources)
    {
        var everything = string.Concat(sources.Select(source => $"{source.Name}\n{source.Text.Length}\n{source.Text}\n"));
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(everything)))[..FingerprintLength].ToLowerInvariant();
    }

    private static IEnumerable<(string Name, string Text)> ReadSources(PEReader program, MetadataReader metadata)
    {
        if (program.PEHeaders.CorHeader is not { ResourcesDirectory.Size: > 0 } header) yield break;
        var resources = program.GetSectionData(header.ResourcesDirectory.RelativeVirtualAddress);
        foreach (var resource in metadata.ManifestResources.Select(metadata.GetManifestResource).Where(resource => resource.Implementation.IsNil))
        {
            var name = metadata.GetString(resource.Name).Replace('\\', '/');
            if (!name.StartsWith(SourcePrefix, StringComparison.Ordinal)) continue;
            var content = resources.GetReader((int)resource.Offset, resources.Length - (int)resource.Offset);
            yield return (name, ToSameText(content.ReadBytes(content.ReadInt32())));
        }
    }

    private static string ToSameText(byte[] content)
    {
        using var reader = new StreamReader(new MemoryStream(content), Encoding.UTF8);
        return reader.ReadToEnd().ReplaceLineEndings("\n");
    }
}
