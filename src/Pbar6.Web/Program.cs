using System.Globalization;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Pbar6.Tool.Repository;
using Pbar6.Tool.Repository.Programs;
using Pbar6.Web.Hosting;

CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;
var repository = FindRepository();
var settings = WebSettings.Read(Environment.GetEnvironmentVariable, PublishedPrograms.ExistIn(repository));
Environment.CurrentDirectory = repository.Path;
await using var application = WebProgram.Create(repository, settings);
await application.StartAsync();
if (!settings.IsDeployed) application.Logger.LogInformation("The UI is ready: http://localhost:{Port}", settings.Port);
await application.WaitForShutdownAsync();

static RepositoryFolder FindRepository()
{
    var published = new RepositoryFolder(Path.Combine(AppContext.BaseDirectory, "repository"));
    return PublishedPrograms.ExistIn(published) ? published : RepositoryFolder.Find(Environment.CurrentDirectory);
}
