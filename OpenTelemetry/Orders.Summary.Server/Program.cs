using Orders.Data;
using Orders.Hosting;
using Orders.Summary.Server.EventHandlers;

namespace Orders.Summary.Server;

internal class Program
{
    private static async Task Main()
    {
        await ProjectionHost.RunAsync<OrderHandler>(OrderProjections.Summary);
    }
}
