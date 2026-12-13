using System.Reflection;
using Microsoft.Extensions.Configuration;
using Shuttle.Contract;

namespace Orders.Hosting;

public static class ConfigurationBuilderExtensions
{
    extension(IConfigurationBuilder configurationBuilder)
    {
        /// <summary>
        ///     Adds the `appsettings.json` file, the sample's user secrets (which hold the `Recall` connection string) and
        ///     the environment variables.
        /// </summary>
        public IConfigurationBuilder AddOrdersConfiguration(Assembly assembly)
        {
            return Guard.AgainstNull(configurationBuilder)
                .AddJsonFile(HostConfiguration.GetAppSettingsPath())
                .AddUserSecrets(Guard.AgainstNull(assembly), optional: true)
                .AddEnvironmentVariables();
        }
    }
}
