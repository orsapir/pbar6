namespace Pbar6.Core.Histories;

public sealed record HistoryPosition(string Target, string Id)
{
    private const char Separator = '|';

    public static HistoryPosition Parse(string text)
    {
        var separatorIndex = text.IndexOf(Separator);
        return new HistoryPosition(text[..separatorIndex], text[(separatorIndex + 1)..]);
    }

    public override string ToString() => $"{Target}{Separator}{Id}";
}
