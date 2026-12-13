# OpenTelemetry sample

This sample demonstrates [Shuttle.Recall.OpenTelemetry](https://www.nuget.org/packages/Shuttle.Recall.OpenTelemetry). An order is saved as an event stream, and its event is then processed by three projections, each hosted by its own server. The whole flow, from the browser's HTTP request to the last projection, shows up in Grafana as **one distributed trace**, with **correlated logs** and **metrics**.

The telemetry is exported over OTLP to the [Grafana LGTM stack](https://github.com/grafana/docker-otel-lgtm) (**L**oki for logs, **G**rafana for the UI, **T**empo for traces, **M**imir/Prometheus for metrics), which runs locally in a single Docker container.

## How it works

```mermaid
sequenceDiagram
    participant Vue as Orders.Vue
    participant Api as Orders.WebApi
    participant Store as Event store (Sql Server)
    participant Summary as Orders.Summary.Server
    participant Risk as Orders.Risk.Server
    participant Fulfilment as Orders.Fulfilment.Server

    Vue->>Api: POST /v1/orders
    Api->>Store: save OrderRegistered
    Api-->>Vue: 202 Accepted (order id + trace id)
    par each projection polls the event store
        Store->>Summary: OrderRegistered (order-summary)
        Store->>Risk: OrderRegistered (order-risk)
        Store->>Fulfilment: OrderRegistered (order-fulfilment)
    end
    loop every second until completed
        Vue->>Api: GET /v1/orders/{id}
    end
```

1. The Vue application posts an order to the web-api.
2. The web-api registers an `Order` aggregate and saves its `OrderRegistered` event to the Sql Server event store.  The web-api also runs Recall's primitive event sequencer, which assigns the sequence numbers that projections process events in.
3. Each server hosts one projection (`order-summary`, `order-risk` or `order-fulfilment`).  It picks up the event, simulates some work (a random 250–1250 ms delay in a span of its own), and writes its result to the `orders.ProjectionResult` table.
4. The Vue application polls the web-api, which loads the aggregate and the projection results, and shows each projection's result as it comes in. Once all three have completed, the order shows as **Completed**, with a **View trace** link that opens the trace in Grafana.

Recall's `TraceContextMiddleware` writes the W3C `traceparent` (and any baggage) into the `EventEnvelope` headers of each saved event.  On the processing side, the `EventActivityMiddleware` starts the projection's span as a child of that context. That is how the trace continues from the web-api, through the event store, to every projection, without any changes to the event handlers.

## Projects

| Project | Description |
| --- | --- |
| `Orders` | The event-sourced `Order` aggregate and its `OrderRegistered` event. |
| `Orders.Data` | The read model: each projection's result in the `orders.ProjectionResult` table (`IProjectionResultRepository` / `IProjectionResultQuery`), and the hosted service that creates the database and the table. |
| `Orders.WebApi.Contracts` | The HTTP payloads: `RegisterOrder`, `OrderRegistration` and `Order`. |
| `Orders.Hosting` | Shared hosting concerns: configuration (`appsettings.json` and user secrets), the OpenTelemetry SDK registration (`AddOrdersTelemetry`), the Serilog OTLP sink (`WriteToOpenTelemetry`), the event store (`UseOrdersEventStore`), the sample's own `ActivitySource`/`Meter` (`OrdersTelemetry`), the `IWorkSimulator` and the `ProjectionHost` that every server runs. |
| `Orders.WebApi` | Minimal API on http://localhost:5190: `POST /v1/orders` and `GET /v1/orders/{id}` (Scalar UI at `/scalar/v1`). |
| `Orders.Summary.Server` | Hosts the `order-summary` projection. |
| `Orders.Risk.Server` | Hosts the `order-risk` projection. |
| `Orders.Fulfilment.Server` | Hosts the `order-fulfilment` projection. |
| `Orders.Vue` | Vue 3 front-end on http://localhost:3021, styled with Tailwind CSS 4 and using Vuetify 4 components. |

Each process reports under its own `service.name`: `orders-webapi`, `orders-summary-server`, `orders-risk-server` and `orders-fulfilment-server`.

## Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download)
- [Node.js](https://nodejs.org/) 22 or later
- [Docker](https://www.docker.com/) (Docker Desktop on Windows/macOS)
- A SQL Server instance, for example an existing local container on port `1433`

The sample uses Shuttle.Recall 24.1.0, the first version in which the trace context is carried through the event envelope. In earlier versions the projection's span is not connected to the trace that saved the event.

## 1. Start the LGTM stack

From this folder (`OpenTelemetry`):

```bash
docker compose up -d
```

This starts the LGTM stack (see `docker-compose.yml`):

| Container | Image | Host port | Purpose |
| --- | --- | --- | --- |
| `recall-otel-lgtm` | `grafana/otel-lgtm` | `3300` | Grafana UI: http://localhost:3300 |
| | | `4317` | OTLP gRPC receiver (used by the sample) |
| | | `4318` | OTLP HTTP receiver |

The container includes its own Loki, Tempo, Prometheus and OpenTelemetry Collector, and publishes only the ports above. It can therefore run next to an existing Grafana / Loki / Mimir setup, provided nothing else is listening on `3300`, `4317` or `4318`.

The Shuttle.Hopper OpenTelemetry sample's LGTM container (`hopper-otel-lgtm`) uses the same ports. If it is already running, use it instead, since the telemetry of both samples can go to one stack. Otherwise stop it first (`docker stop hopper-otel-lgtm`).

The LGTM container takes about a minute to start all of its components (Grafana is the last). It is ready once its log lists the endpoints and http://localhost:3300 responds:

```bash
docker logs -f recall-otel-lgtm
```

Open Grafana at http://localhost:3300. Anonymous access is enabled; should a sign-in be requested, the default credentials are `admin` / `admin`.

The Grafana port is mapped to `3300` rather than `3000` to avoid clashing with local dev servers. If you change it, also change `VITE_GRAFANA_URL` in `Orders.Vue/.env`.

## 2. Set the connection string

All of the projects share the user secrets id `shuttle-recall-opentelemetry-sample` (see `Directory.Build.props`), so the connection string has to be set only once:

```bash
dotnet user-secrets set "ConnectionStrings:Recall" "Server=localhost,1433;Database=RecallOpenTelemetry;User Id=sa;Password=<password>;TrustServerCertificate=true" --id shuttle-recall-opentelemetry-sample
```

The database doesn't need to exist. On startup each process creates it if it is missing, along with the `orders.ProjectionResult` table. Recall creates its own tables in the `recall` schema (`EventType`, `IdKey`, `PrimitiveEvent`, `Projection`, `ImmediateProjectionEvent`).

The connection string may also be set as the `ConnectionStrings__Recall` environment variable.

## 3. Run the web-api and the servers

Each .NET project's `Properties/launchSettings.json` sets `CONFIGURATION_FOLDER` to `.`, which is where `appsettings.json` is read from.

Four processes have to run at the same time: `Orders.WebApi`, `Orders.Summary.Server`, `Orders.Risk.Server` and `Orders.Fulfilment.Server`. Because `dotnet run` only returns once the application stops, running the four `dotnet run` commands one after the other in a single terminal starts only the first one. Use one of the options below.

### Option 1: `run.ps1` (recommended)

The `run.ps1` script in this folder builds the solution once and then starts each project with `dotnet run --no-build`, so that the four projects don't build the shared projects at the same time (and fail on locked files). It runs in PowerShell 7 (`pwsh`) and in Windows PowerShell 5.1:

```powershell
./run.ps1                          # each project in its own console window (default)
./run.ps1 -Mode Tabs               # each project in its own tab of a new Windows Terminal window
./run.ps1 -Mode Console            # all projects in the current console; Ctrl+C stops them all
./run.ps1 -IncludeVue              # also start the Vue application (step 4), running `npm install` if needed
./run.ps1 -NoBuild                 # skip the build
```

| Mode | Description |
| --- | --- |
| `Windows` | The default. Each project runs in a console window of its own, titled after the project. Close a window (or press Ctrl+C in it) to stop that project. Windows only. |
| `Tabs` | Each project runs in a tab of a new [Windows Terminal](https://aka.ms/terminal) window. Requires `wt` on the `PATH`. |
| `Console` | All projects run in the current console and their output is interleaved; Ctrl+C stops them all. This is also the mode that is used on Linux and macOS. |

If script execution is blocked, run it with `pwsh -ExecutionPolicy Bypass -File ./run.ps1`.

### Option 2: Visual Studio

`OpenTelemetry.slnLaunch` contains a shared multi-project launch profile, **Orders (web-api + servers)**, which starts all four projects (Visual Studio 2022 17.11 or later). Open `OpenTelemetry.slnx`, select the profile in the startup project drop-down on the toolbar and press F5 (or Ctrl+F5 to run without debugging).

To set it up by hand instead: right-click the solution, select **Configure Startup Projects…**, select **Multiple startup projects** and set the **Action** of the four projects to **Start**.

### Option 3: Rider

`.run/Orders.run.xml` contains a compound run configuration, **Orders (web-api + servers)**, that starts the launch profiles of all four projects. Open `OpenTelemetry.slnx`, select the configuration in the run configurations drop-down and run (or debug) it.

To set it up by hand instead: select **Edit Configurations…**, add a **Compound** configuration and add the launch settings configuration of each of the four projects to it.

### Option 4: Manually from the command line

Build once, then run each project in its own terminal, from this folder:

```bash
dotnet build OpenTelemetry.slnx
dotnet run --no-build --project Orders.WebApi/Orders.WebApi.csproj
dotnet run --no-build --project Orders.Summary.Server/Orders.Summary.Server.csproj
dotnet run --no-build --project Orders.Risk.Server/Orders.Risk.Server.csproj
dotnet run --no-build --project Orders.Fulfilment.Server/Orders.Fulfilment.Server.csproj
```

The same can be done with a single PowerShell command that opens a window per project, which is what `./run.ps1` does:

```powershell
dotnet build OpenTelemetry.slnx; "Orders.WebApi","Orders.Summary.Server","Orders.Risk.Server","Orders.Fulfilment.Server" | ForEach-Object { Start-Process pwsh -ArgumentList "-NoExit","-Command","dotnet run --no-build --project $_/$_.csproj" }
```

On Linux or macOS, the projects can be started as background jobs of the current shell (their output is interleaved):

```bash
dotnet build OpenTelemetry.slnx
trap 'kill $(jobs -p) 2>/dev/null' INT TERM
for project in Orders.WebApi Orders.Summary.Server Orders.Risk.Server Orders.Fulfilment.Server; do
  dotnet run --no-build --project "$project/$project.csproj" &
done
wait                                  # Ctrl+C stops them all
```

### Once the projects are running

The console output ends each log line with the trace id, so you can already see the same id appear in all four processes.

## 4. Run the Vue application

```bash
cd Orders.Vue
npm install
npm run dev
```

Open http://localhost:3021, enter a customer name and an amount, and select **Submit order**. The order is listed as **Processing**, and each projection's result appears as that projection completes. After a second or two the order shows as **Completed**, with the time from registration until the last projection completed. Submit a few orders so that the metrics have something to show.

The web-api URL and the Grafana URL are set in `Orders.Vue/.env` (`VITE_ORDERS_API_URL` and `VITE_GRAFANA_URL`).

## 5. View the results in Grafana

Traces show up within a few seconds. Metrics are exported every 10 seconds (`Orders:Telemetry:MetricExportIntervalMilliseconds`).

### Traces (Tempo)

The quickest way is the **View trace** link next to an order in the Vue application, which opens the trace in Grafana's **Explore** view.

To find traces yourself:

1. In Grafana open **Explore** (compass icon in the left menu) and select the **Tempo** data source.
2. Either paste a trace id (shown under each order in the Vue application and at the end of each console log line) into the **TraceQL** query, or select the **Search** query type and filter on **Service Name** `orders-webapi`.
3. Select **Run query**, then a trace in the results.

You can also find traces with TraceQL queries such as:

```
{ resource.service.name = "orders-webapi" && span.http.request.method = "POST" }
{ span.orders.order_id = "<order id>" }
{ span.recall.projection.name = "order-risk" }
```

The trace contains spans from all four services:

```
orders-webapi             POST /v{version:apiVersion}/orders                   (ASP.NET Core request)
orders-webapi               GetEventStreamMiddleware                           (Recall: load the aggregate)
orders-webapi               SaveEventStreamMiddleware              [producer]  (Recall: save the event stream)
orders-summary-server         Orders.Events.v1.OrderRegistered     [consumer]  (Recall: order-summary handles the event)
orders-summary-server           summarise-order                                (Orders: simulated work)
orders-risk-server            Orders.Events.v1.OrderRegistered     [consumer]  (Recall: order-risk handles the event)
orders-risk-server              assess-risk
orders-fulfilment-server      Orders.Events.v1.OrderRegistered     [consumer]  (Recall: order-fulfilment handles the event)
orders-fulfilment-server        schedule-fulfilment
```

The `SaveEventStreamMiddleware` span covers saving the event stream. Its trace context is the one written to the event envelopes, so it is the parent of the span in which each projection handles the event.

Things to look at:

- The gap between the end of the `SaveEventStreamMiddleware` span and the start of a projection's span is the time it took to sequence the event and for the projection to pick it up (including the projection's polling).
- `SaveEventStreamMiddleware` carries `recall.id` (the aggregate id), `recall.event_stream.version` and `recall.events.count`. The projection spans carry `recall.id`, `recall.event.id`, `recall.event.type`, `recall.event.version`, `recall.projection.name` and `recall.projection.sequence_number`.
- The `summarise-order`, `assess-risk` and `schedule-fulfilment` spans carry `orders.order_id`. The web-api only adds that value as **baggage** on the request's activity. Recall carries the baggage in the event envelope headers along with the trace context, and each projection reads it from there.
- The projection spans also carry `orders.projection.detail`, the result of the projection. Each event handler adds it to its projection's span, which it gets from `context.MiddlewareContext.Features.Get<CompositeActivityFeature>()`.

### Logs (Loki)

1. In **Explore** select the **Loki** data source.
2. Switch the query editor to **Code** and enter, for example:

   ```
   {service_name=~"orders-.*"}
   ```

   To see only the log lines of a single trace, across all four services:

   ```
   {service_name=~"orders-.*"} | trace_id="<trace id>"
   ```

3. Expand a log line to see its attributes, such as `OrderId` and `CustomerName` (from the Serilog message template), and its `trace_id` / `span_id`.

The logs are written by Serilog. Because Serilog records the current `Activity`'s trace and span ids on each log event, and the Serilog OpenTelemetry sink exports them, every log line written inside a projection's event handler is linked to the trace. In the Tempo trace view, the log icon next to a span (**Logs for this span**) jumps to the matching log lines.

### Metrics (Prometheus / Mimir)

1. In **Explore** select the **Prometheus** data source.
2. Use the **Metrics browser** (or start typing `recall_` or `orders_`) to see the available metrics.

OpenTelemetry metric names are translated to Prometheus names: dots become underscores, counters get a `_total` suffix, and the unit is appended (`ms` becomes `_milliseconds`). The `service.name` of each process becomes the `job` label. Some useful queries:

```promql
# events saved to the event store, per event type
sum by (recall_event_type) (recall_primitive_events_saved_total)

# events handled per second, per projection
sum by (recall_projection_name) (rate(recall_events_handled_total[1m]))

# Recall infrastructure operations, per service and operation
sum by (job, recall_operation) (increase(recall_operations_total[5m]))

# 95th percentile of the time from saving an event until a projection has processed it
histogram_quantile(0.95, sum by (le, orders_projection) (rate(orders_projection_lag_milliseconds_bucket[5m])))

# 95th percentile of the time from registration until all three projections have completed (recorded by the web-api)
histogram_quantile(0.95, sum by (le) (rate(orders_processing_duration_milliseconds_bucket[5m])))

# average simulated work duration per projection
sum by (orders_operation) (rate(orders_work_duration_milliseconds_sum[5m]))
  / sum by (orders_operation) (rate(orders_work_duration_milliseconds_count[5m]))

# orders registered vs completed
sum(orders_registered_total)
sum(orders_completed_total)
```

The full list of Recall metrics is in the [Shuttle.Recall.OpenTelemetry README](https://github.com/Shuttle/Shuttle.Recall/tree/master/Shuttle.Recall.OpenTelemetry). Each process also exports .NET runtime metrics (`dotnet_*`, for example `dotnet_gc_collections_total`), and the web-api exports ASP.NET Core metrics (`http_server_request_duration_seconds_*`).

These names were checked against `grafana/otel-lgtm` v0.43.0 (Prometheus 3.16). If a name doesn't match in another version, look it up in the metrics browser.

### Drilldown apps

Recent Grafana versions also have **Drilldown** apps (left menu: **Drilldown → Traces / Logs / Metrics**), which let you browse the same data without writing queries; filter on `service.name` / `service_name` starting with `orders-`.

## How the instrumentation is wired

Recall is instrumented with a single call on the `RecallBuilder`. Each server does it in `Orders.Hosting/ProjectionHost.cs`:

```csharp
services
    .AddRecall(options =>
    {
        options.EventProcessing.IncludedProjections = [projectionName];
    })
    .AddOpenTelemetry()
    .UseOrdersEventStore(connectionString)
    .UseSqlServerEventProcessing()
    .AddProjection<THandler>(projectionName);
```

`IncludedProjections` limits each server to its own projection. The Sql Server event processing otherwise claims any projection in the `Projection` table that is behind, including those that other processes registered.

The package only uses `System.Diagnostics` (`ActivitySource` / `Meter`), so the OpenTelemetry SDK still has to subscribe to the `Shuttle.Recall` names and export the data. That is done in `Orders.Hosting/ServiceCollectionExtensions.cs`:

```csharp
services.AddOpenTelemetry()
    .ConfigureResource(resource => resource.AddService(telemetryOptions.ServiceName))
    .WithTracing(builder => builder
        .SetSampler(new ParentBasedSampler(new IgnoreRootSpanSampler(telemetryOptions.IgnoredRootSpanNames)))
        .AddSource(RecallTelemetry.ActivitySourceName, OrdersTelemetry.ActivitySourceName)
        .AddOtlpExporter(...))
    .WithMetrics(builder => builder
        .AddMeter(RecallTelemetry.MeterName, OrdersTelemetry.MeterName)
        .AddRuntimeInstrumentation()
        .AddOtlpExporter(...));
```

The web-api adds ASP.NET Core instrumentation on top of that. Its tracing filter only records `POST` requests, so the front-end's status polling doesn't create a trace every second.

Logs are exported by Serilog's OpenTelemetry sink (`Orders.Hosting/LoggerConfigurationExtensions.cs`), with the same `service.name` resource attribute.

### The `IgnoreRootSpanSampler`

Recall wraps every save, load and removal of an event stream in a span. The web-api loads the `Order` aggregate each time the front-end polls an order's status. Those polling requests aren't traced, so each of these `GetEventStreamMiddleware` spans has no parent and would show up in Tempo as a separate single-span trace, every second per order. Loading the aggregate while registering an order happens within the `POST` request's span, so it is unaffected.

The web-api therefore uses a `ParentBasedSampler` whose root sampler (`IgnoreRootSpanSampler`) drops root spans with a name listed in `Orders:Telemetry:IgnoredRootSpanNames`. Remove `GetEventStreamMiddleware` from that list in the web-api's `appsettings.json` to see those spans.

A projection doesn't start a span while it polls without finding an event, so the servers need no such filter.

## Configuration

Each project's `appsettings.json` has an `Orders:Telemetry` section:

```json
"Orders": {
  "Telemetry": {
    "ServiceName": "orders-webapi",
    "OtlpEndpoint": "http://localhost:4317",
    "MetricExportIntervalMilliseconds": 10000,
    "IgnoredRootSpanNames": [
      "GetEventStreamMiddleware"
    ]
  }
}
```

| Setting | Description |
| --- | --- |
| `ServiceName` | The OpenTelemetry `service.name` resource attribute (`job` label in Prometheus, `service_name` label in Loki). |
| `OtlpEndpoint` | The OTLP gRPC endpoint of the collector in the LGTM container. |
| `MetricExportIntervalMilliseconds` | How often metrics are exported; the OpenTelemetry default is 60 seconds. |
| `IgnoredRootSpanNames` | Root spans that are dropped by the `IgnoreRootSpanSampler`. |

The connection string is the `Recall` connection string in the user secrets (see step 2).

## Clean up

```bash
docker compose down        # stop the container, keep the telemetry data
docker compose down -v     # stop the container and remove the telemetry data
```

To remove the sample's data, drop the `RecallOpenTelemetry` database.

## Troubleshooting

- **`A connection string named 'Recall' is required`:** set the user secret (see step 2), or the `ConnectionStrings__Recall` environment variable.
- **Nothing in Grafana:** check that the LGTM container is running (`docker ps`), that it has finished starting (`docker logs recall-otel-lgtm`), and that nothing else is listening on port `4317`.
- **The order stays in Processing:** check that all three servers are running. A projection whose event handler fails keeps retrying the event; its `FailureCount` and `FailureMessage` are in the `recall.Projection` table, and the error is recorded on the projection's span.
- **A projection's result never appears, but its position moved on:** another process processed that projection without its event handler. This happens when a server is not limited to its own projection with `IncludedProjections`.
- **`Environment variable CONFIGURATION_FOLDER has not been set`:** run the projects using their launch profile (the default for `dotnet run`), or set `CONFIGURATION_FOLDER` to the folder that contains `appsettings.json`.
