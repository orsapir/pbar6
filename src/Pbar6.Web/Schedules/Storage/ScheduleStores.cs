using Microsoft.Extensions.DependencyInjection;
using Pbar6.Sql.Storage;
using Pbar6.Tool.Schedules;
using Pbar6.Web.Places;

namespace Pbar6.Web.Schedules.Storage;

public sealed class ScheduleStores(PlaceCatalog places)
{
    public ScheduleStore Open(string place) => new(places.Open(place).GetRequiredService<TaskDatabase>().Database);
}
