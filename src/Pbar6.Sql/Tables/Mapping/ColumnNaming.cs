using System.ComponentModel.DataAnnotations.Schema;
using System.Reflection;

namespace Pbar6.Sql.Tables.Mapping;

public static class ColumnNaming
{
    public static bool IsColumn(MemberInfo property) => !property.IsDefined(typeof(NotMappedAttribute));

    public static string FindName(MemberInfo property) => property.GetCustomAttribute<ColumnAttribute>()?.Name ?? JsonNamingPolicy.SnakeCaseUpper.ConvertName(property.Name);
}
