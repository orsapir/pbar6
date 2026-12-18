namespace Pbar6.Tool;

public sealed record PlaceChoice(string? Place, IReadOnlyList<string> OtherWords)
{
    private const string Option = "--on";

    public static PlaceChoice Read(IReadOnlyList<string> words)
    {
        var position = words.ToList().IndexOf(Option);
        return position < 0 || position + 1 >= words.Count ? new PlaceChoice(null, words) : new PlaceChoice(words[position + 1], [.. words.Take(position), .. words.Skip(position + 2)]);
    }
}
