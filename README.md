# Shuttle.Recall.Samples

Samples demonstrating the use of Shuttle.Recall Event Sourcing and Event Processing.

## Orders

A multi-project sample (`Orders/Orders.slnx`) showing a realistic, message-driven event-sourced service backed by SQL Server:

- **`Orders`** — the `Order` domain/aggregate (`Register`, `AddItem`, raising `Registered`/`ItemAdded` events).
- **`Orders.Server`** — a host that registers `Shuttle.Recall` with `Shuttle.Recall.SqlServer.Storage` and `Shuttle.Recall.SqlServer.EventProcessing`, and an `OrderHandler` projection that builds an EF Core read model (`Orders.Data`). It also wires up `Shuttle.Hopper` (using Azure Storage Queues / Azurite) to handle `CreateOrder` commands, demonstrating both eventual and immediate-consistency (`WithImmediateConsistency()`) saves, as well as an outbox-style failure/retry path.
- **`Orders.Client`** — a Terminal.Gui console client that sends `CreateOrder` commands over the bus.
- **`Orders.Data`** — the EF Core read-model project; see its own `README.md` for migration commands.

Bring up SQL Server and Azurite (see the sample's own configuration) and run `Orders.Server` followed by `Orders.Client`.

## OpenTelemetry

A sample (`OpenTelemetry/OpenTelemetry.slnx`) that demonstrates [Shuttle.Recall.OpenTelemetry](https://www.nuget.org/packages/Shuttle.Recall.OpenTelemetry). A Vue front-end and a minimal web-api save an order's events, which are then processed by three projections, each in its own server. The distributed trace, logs and metrics are viewed in the Grafana LGTM stack running locally in Docker. See [`OpenTelemetry/README.md`](OpenTelemetry/README.md).
