using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Orders.Data;
using Serilog;
using Shuttle.Contract;
using Shuttle.Recall;
using Shuttle.Recall.OpenTelemetry;
using Shuttle.Recall.SqlServer.EventProcessing;

namespace Orders.Hosting;

/// <summary>
///     Runs a server that hosts a single projection: the three servers differ only in the projection's name, its event
///     handler and their `appsettings.json` (service name).
/// </summary>
public static class ProjectionHost
{
    public static async Task RunAsync<THandler>(string projectionName, CancellationToken cancellationToken = default) where THandler : class
    {
        Guard.AgainstEmpty(projectionName);

        Directory.SetCurrentDirectory(AppDomain.CurrentDomain.BaseDirectory);

        var configuration = new ConfigurationBuilder()
            .AddOrdersConfiguration(typeof(THandler).Assembly)
            .Build();

        var telemetryOptions = configuration.GetTelemetryOptions();

        Log.Logger = new LoggerConfiguration()
            .ReadFrom.Configuration(configuration)
            .WriteToOpenTelemetry(telemetryOptions)
            .CreateLogger();

        try
        {
            var connectionString = configuration.GetRecallConnectionString();

            await Host.CreateDefaultBuilder()
                .ConfigureServices(services =>
                {
                    services
                        .AddSingleton<IConfiguration>(configuration)
                        .AddLogging(builder =>
                        {
                            builder
                                .ClearProviders()
                                .AddSerilog(dispose: true);
                        })
                        .AddOrdersTelemetry(telemetryOptions);

                    services
                        .AddOrdersData(connectionString)
                        .AddRecall(options =>
                        {
                            // The Sql Server event processing claims any projection in the `Projection` table that is
                            // behind, also those registered by other processes, unless it is limited to its own.
                            options.EventProcessing.IncludedProjections = [projectionName];
                            options.EventProcessing.ProjectionThreadCount = 1;
                            options.EventProcessing.ProjectionProcessorIdleDurations =
                            [
                                TimeSpan.FromMilliseconds(250),
                                TimeSpan.FromMilliseconds(500),
                                TimeSpan.FromSeconds(1)
                            ];
                        })
                        .AddOpenTelemetry()
                        .UseOrdersEventStore(connectionString)
                        .UseSqlServerEventProcessing()
                        .AddProjection<THandler>(projectionName);
                })
                .Build()
                .RunAsync(cancellationToken);
        }
        catch (Exception ex)
        {
            Log.Fatal(ex, "[{ProjectionName}] : the server has stopped unexpectedly", projectionName);

            throw;
        }
        finally
        {
            await Log.CloseAndFlushAsync();
        }
    }
}
