using Microsoft.Extensions.DependencyInjection;
using Pbar6.LaptopServer;
using Pbar6.LaptopServer.Playgrounds;
using Pbar6.Scripting.Commands.Choosing;
using Pbar6.Scripting.Hosting;

return await CommandHost.Run(["serve", .. args], services =>
{
    services.AddSingleton<IPlayground>(provider => provider.GetRequiredService<CommandArguments>().Has("real") ? new RealPlayground() : new LaptopPlayground());
    services.AddCommand<ServeCommand>();
});
