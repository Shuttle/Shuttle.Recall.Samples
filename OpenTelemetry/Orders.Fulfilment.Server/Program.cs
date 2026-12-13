using Orders.Data;
using Orders.Hosting;
using Orders.Fulfilment.Server.EventHandlers;

namespace Orders.Fulfilment.Server;

internal class Program
{
    private static async Task Main()
    {
        await ProjectionHost.RunAsync<OrderHandler>(OrderProjections.Fulfilment);
    }
}
