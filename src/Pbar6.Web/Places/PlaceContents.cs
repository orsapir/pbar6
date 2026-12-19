namespace Pbar6.Web.Places;

public sealed record PlaceContents(IReadOnlyList<NamedSource> DataSources, IReadOnlyList<string> Indices, IReadOnlyList<string> Topics, IReadOnlyList<string> Datasets);
