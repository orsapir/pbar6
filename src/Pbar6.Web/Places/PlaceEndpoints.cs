using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Pbar6.Scripting.DataSources;
using Pbar6.Sql.Access;
using Pbar6.Tool.Templates.Tables;
using Pbar6.Web.Commands;
using Pbar6.Web.Hosting;

namespace Pbar6.Web.Places;

public static class PlaceEndpoints
{
    public static void MapPlaces(this IEndpointRouteBuilder routes)
    {
        routes.MapGet("/api/session", (PlaceCatalog places, CommandCatalog commands, WebSettings settings) => new { settings.IsDeployed, opensRequests = settings.GitLab is not null, settings.MayChangeProduction, Places = places.ReadAll(), Commands = commands });
        routes.MapGet("/api/places/{place}/contents", (string place, PlaceCatalog places) => places.ReadContents(place));
        routes.MapGet("/api/places/{place}/questions", (string place, bool changesData, bool mayDelete, PlaceCatalog places, bool onlyOwnTables = false) => places.ListQuestions(place, changesData, mayDelete, onlyOwnTables));
        routes.MapGet("/api/places/{place}/tables", (string place, string source, PlaceCatalog places, CancellationToken cancellation) =>
            places.Open(place).GetRequiredService<DataSourceCatalog>().Connect<SqlDatabase>(source).Query(session => session.Read(session.Dialect.SelectTableNames, row => row.Text(0)), cancellation));
        routes.MapGet("/api/places/{place}/columns", async (string place, string table, PlaceCatalog places) =>
            (await ActivatorUtilities.CreateInstance<TableDescriber>(places.Open(place)).Describe(TableReferenceText.Parse(table))).Columns);
    }
}
