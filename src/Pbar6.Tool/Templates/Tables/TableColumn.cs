namespace Pbar6.Tool.Templates.Tables;

public sealed record TableColumn(string Name, string TypeName)
{
    public string PropertyName => Names.ToPascalCase(Name);
}
