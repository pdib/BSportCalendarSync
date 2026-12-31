using Azure.Core;
using Azure.Identity;
using BSportCalendarSyncCore;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using System.IO;

namespace BsportCalendarSyncFunction
{
    internal class Program
    {
        public static void Main(string[] args)
        {
            var host = new HostBuilder()
                .ConfigureFunctionsWebApplication()
                .ConfigureAppConfiguration(builder =>
                {
                    builder
                        .SetBasePath(Directory.GetCurrentDirectory())
                        .AddJsonFile("local.settings.json", optional: true, reloadOnChange: true)
                        .AddEnvironmentVariables();
                })
                .ConfigureServices((context, services) =>
                {
                    var appConfig = new AppConfiguration();
                    context.Configuration
                        .GetRequiredSection("BSportCalendarSyncSettings")
                        .Bind(appConfig);
                    services.AddSingleton(appConfig);
                    services.AddLogging();
                    services.AddApplicationInsightsTelemetryWorkerService();
                    services.ConfigureFunctionsApplicationInsights();
                    services.AddTransient<TokenCredential>(serviceProvider =>
                    {
                        var hostingEnvironment = serviceProvider.GetRequiredService<IHostEnvironment>();
                        var config = serviceProvider.GetRequiredService<AppConfiguration>();
                        if (hostingEnvironment.EnvironmentName == "Development")
                        {
                            return new ClientSecretCredential(config.TenantId, config.AppId, config.AppSecret);
                        }

                        return new DefaultAzureCredential();
                    });
                    services.AddCalendarSyncCore();
                })
                .Build();

            host.Run();
        }
    }
}
