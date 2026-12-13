using Orders.Data;
using Orders.Hosting;
using Orders.Risk.Server.EventHandlers;

namespace Orders.Risk.Server;

internal class Program
{
    private static async Task Main()
    {
        await ProjectionHost.RunAsync<OrderHandler>(OrderProjections.Risk);
    }
}
