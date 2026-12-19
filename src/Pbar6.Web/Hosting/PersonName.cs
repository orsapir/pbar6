using Microsoft.AspNetCore.Http;

namespace Pbar6.Web.Hosting;

public static class PersonName
{
    public const string Header = "X-Pbar-Name";

    private const int MostLetters = 60;

    public static string? Find(HttpContext context)
    {
        if (context.Request.Headers[Header] is not [{ Length: > 0 } encoded]) return null;
        var name = Uri.UnescapeDataString(encoded).Trim();
        return name.Length is > 0 and <= MostLetters && !name.Any(char.IsControl) && !name.StartsWith('-') ? name : null;
    }

    public static string Require(HttpContext context) => Find(context)!;
}
