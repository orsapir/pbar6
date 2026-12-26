using Pbar6.Scripting.Hosting.Logs;
using System.Text;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Pbar6.Scripting.Commands.Choosing;
using Pbar6.Scripting.Commands.Output;
using Pbar6.Scripting.Configuration;

namespace Pbar6.Scripting.Hosting;

public static class CommandHost
{
    private static readonly UTF8Encoding WithoutMark = new(false);

    public static async Task<int> Run(string[] words, Action<IServiceCollection> register, LoggingSettings? logging = null)
    {
        if (Console.IsOutputRedirected) Console.OutputEncoding = WithoutMark;
        var builder = Host.CreateEmptyApplicationBuilder(new HostApplicationBuilderSettings());
        builder.Logging.AddPbar6Logging(logging ?? LoggingChoice.Read());
        builder.Services.Configure<ConsoleLifetimeOptions>(options => options.SuppressStatusMessages = true);
        builder.Services.AddSingleton(new CommandArguments(words));
        builder.Services.AddPlatform();
        register(builder.Services);
        using var host = builder.Build();
        await host.StartAsync();
        var exitCode = await Execute(host.Services);
        await host.StopAsync();
        return exitCode;
    }

    private static async Task<int> Execute(IServiceProvider services)
    {
        try
        {
            return await services.GetRequiredService<CommandSelector>().Execute(services.GetRequiredService<IHostApplicationLifetime>().ApplicationStopping);
        }
        catch (Exception problem) when (KnownProblem.Includes(problem))
        {
            services.GetRequiredService<ILoggerFactory>().CreateLogger(nameof(CommandHost)).LogError("{Problem}", KnownProblem.Describe(problem));
            return KnownProblem.FindExitCode(problem);
        }
    }
}
