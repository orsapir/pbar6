namespace Pbar6.Tests.World.Helpers;

public static class JsonObjectExtensions
{
    public static JsonObject Without(this JsonObject document, string field)
    {
        var copy = (JsonObject)document.DeepClone();
        copy.Remove(field);
        return copy;
    }
}
