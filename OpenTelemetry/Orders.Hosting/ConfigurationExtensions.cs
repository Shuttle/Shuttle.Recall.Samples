using Microsoft.Extensions.Configuration;
using Shuttle.Contract;

namespace Orders.Hosting;

public static class ConfigurationExtensions
{
    extension(IConfiguration configuration)
    {
        /// <summary>
        ///     The `Recall` connection string, which points to the Sql Server database that holds the event store, the
        ///     projections' positions and the projection results.
        /// </summary>
        public string GetRecallConnectionString()
        {
            return Guard.AgainstNull(configuration).GetConnectionString("Recall") ?? throw new ApplicationException("A connection string named 'Recall' is required: set it with `dotnet user-secrets set \"ConnectionStrings:Recall\" \"<connection string>\" --id shuttle-recall-opentelemetry-sample` (see the README).");
        }

        public TelemetryOptions GetTelemetryOptions()
        {
            var telemetryOptions = new TelemetryOptions();

            Guard.AgainstNull(configuration).GetSection(TelemetryOptions.SectionName).Bind(telemetryOptions);

            return telemetryOptions;
        }
    }
}
