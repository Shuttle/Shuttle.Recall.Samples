using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Shuttle.Contract;

namespace Orders.Data;

public static class ServiceCollectionExtensions
{
    extension(IServiceCollection services)
    {
        /// <summary>
        ///     Registers the projection result repository and query, and the hosted service that creates the database
        ///     structures.  Call before `AddRecall`, so that the database exists before Recall creates its tables.
        /// </summary>
        public IServiceCollection AddOrdersData(string connectionString)
        {
            Guard.AgainstNull(services);
            Guard.AgainstEmpty(connectionString);

            services.Configure<OrdersDataOptions>(options => options.ConnectionString = connectionString);
            services.AddSingleton<IProjectionResultRepository, ProjectionResultRepository>();
            services.AddSingleton<IProjectionResultQuery, ProjectionResultQuery>();
            services.AddSingleton<IHostedService, OrdersDatabaseHostedService>();

            return services;
        }
    }
}
