using System.Linq.Expressions;
using System.Reflection;

namespace Pbar6.Scripting.Flows.Rules;

public static class PropertySelector
{
    public static PropertyInfo Find<TRow, TValue>(Expression<Func<TRow, TValue>> selector)
    {
        var body = selector.Body is UnaryExpression conversion ? conversion.Operand : selector.Body;
        return (body as MemberExpression)?.Member as PropertyInfo ?? throw new ArgumentException($"'{selector}' must name one property, such as order => order.Country.");
    }
}
