using Microsoft.Extensions.DependencyInjection;

namespace Pbar6.Web.Places;

public sealed record OpenPlace(ServiceProvider Services, DateTime ChangedAt);
