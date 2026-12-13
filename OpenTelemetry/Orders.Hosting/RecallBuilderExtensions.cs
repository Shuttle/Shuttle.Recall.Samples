using Shuttle.Contract;
using Shuttle.Recall;
using Shuttle.Recall.SqlServer.Storage;

namespace Orders.Hosting;

public static class RecallBuilderExtensions
{
    extension(RecallBuilder recallBuilder)
    {
        /// <summary>
        ///     Uses the Sql Server event store in the `recall` schema of the `Recall` database.
        /// </summary>
        public RecallBuilder UseOrdersEventStore(string connectionString)
        {
            Guard.AgainstNull(recallBuilder);
            Guard.AgainstEmpty(connectionString);

            return recallBuilder.UseSqlServerEventStorage(options =>
            {
                options.ConnectionString = connectionString;
                options.Schema = "recall";
            });
        }
    }
}
