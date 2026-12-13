# Orders Sample

## Running the sample

The sample consists of two processes that run at the same time:

| Project | Description |
| --- | --- |
| `Orders.Server` | Handles the `CreateOrder` commands from its Azure Storage Queues inbox (`orders-server-work`), saves the `Order` event stream to the Sql Server event store, and hosts the `orders` projection that builds the read model. |
| `Orders.Client` | A Terminal.Gui console application that sends `CreateOrder` commands to the server (through a Sql Server outbox) and lists the last five orders from the read model. |

### Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download)
- A SQL Server instance, for example a local container on port `1433`
- [Azurite](https://learn.microsoft.com/azure/storage/common/storage-use-azurite) listening on its default queue port `10001` (`UseDevelopmentStorage=true`), for example:

  ```bash
  docker run -d --name azurite -p 10001:10001 mcr.microsoft.com/azure-storage/azurite azurite-queue --queueHost 0.0.0.0
  ```

### 1. Set the connection strings

The connection strings are read from each project's user secrets:

| Connection string | Used by | Description |
| --- | --- | --- |
| `Storage` | `Orders.Server`, `Orders.Client` | The Sql Server database that contains the event store (`recall_samples` schema). |
| `Orders` | `Orders.Server`, `Orders.Client`, `Orders.Data` | The Sql Server database that contains the read model (`orders` schema) and the client's outbox queue (`recall_samples` schema). |

Both may point to the same database. From this folder (`Orders`):

```bash
dotnet user-secrets set "ConnectionStrings:Storage" "Server=localhost,1433;Database=RecallSamples;User Id=sa;Password=<password>;TrustServerCertificate=true" --project Orders.Server
dotnet user-secrets set "ConnectionStrings:Orders" "Server=localhost,1433;Database=RecallSamples;User Id=sa;Password=<password>;TrustServerCertificate=true" --project Orders.Server
dotnet user-secrets set "ConnectionStrings:Storage" "Server=localhost,1433;Database=RecallSamples;User Id=sa;Password=<password>;TrustServerCertificate=true" --project Orders.Client
dotnet user-secrets set "ConnectionStrings:Orders" "Server=localhost,1433;Database=RecallSamples;User Id=sa;Password=<password>;TrustServerCertificate=true" --project Orders.Client
dotnet user-secrets set "ConnectionStrings:Orders" "Server=localhost,1433;Database=RecallSamples;User Id=sa;Password=<password>;TrustServerCertificate=true" --project Orders.Data
```

The connection strings of `Orders.Server` may also be set as environment variables (`ConnectionStrings__Storage` and `ConnectionStrings__Orders`).

### 2. Create the read model

The read model is created with the EF Core migrations in `Orders.Data`, which use the `Orders` connection string from that project's user secrets. This also creates the database if it doesn't exist:

```bash
dotnet tool install --global dotnet-ef        # if it isn't installed yet
dotnet ef database update --project Orders.Data
```

See [`Orders.Data/README.md`](Orders.Data/README.md) for the other migration commands. Recall creates its own event store and projection tables, and Hopper its queues, when the projects start.

### 3. Run the server and the client

`dotnet run` only returns once the application stops, so each project needs its own console. Start `Orders.Server` first, so that its inbox queue exists before the client sends to it. The client takes over its whole console window, so it can't share a console with the server.

The server reads `appsettings.json` from the current folder, so run each project from its own folder rather than with `--project` from this folder.

**Visual Studio:** `Orders.slnLaunch` contains a shared multi-project launch profile, **Orders (client + server)**, which starts both projects (Visual Studio 2022 17.11 or later). Open `Orders.slnx`, select the profile in the startup project drop-down on the toolbar and press F5 (or Ctrl+F5 to run without debugging).

**Rider:** select **Edit Configurations…**, add a **Compound** configuration, add the `Orders.Server` and `Orders.Client` configurations to it, and run it.

**Command line:** run each project in its own terminal:

```bash
cd Orders.Server
dotnet run
```

```bash
cd Orders.Client
dotnet run
```

On Windows, both can be started in console windows of their own with a single PowerShell command, from this folder. The solution is built once first, so that the two projects don't build the shared projects at the same time:

```powershell
dotnet build Orders.slnx; "Orders.Server","Orders.Client" | ForEach-Object { Start-Process pwsh -WorkingDirectory $_ -ArgumentList "-NoExit","-Command","dotnet run --no-build" }
```

### 4. Use the client

Select a command in the **Message Prompts** window with the arrow keys and press Enter:

| Command | Description |
| --- | --- |
| **Create an order** | Sends a `CreateOrder` command. The server saves the order's events, and the `orders` projection adds the order to the read model shortly afterwards (eventual consistency). |
| **Create an order (immediate consistency)** | Sends a `CreateOrder` command that the server saves `WithImmediateConsistency()`, so that the projection picks up the events without waiting for the primitive event sequencer. |
| **Create an order (fail, to test outbox)** | Sends a `CreateOrder` command within a transaction that then fails. Because the message goes through the Sql Server outbox, it is rolled back with the transaction and never reaches the server. |
| **List last 5 orders** | Lists the five most recently registered orders, and their items, from the read model. |
| **Clear log** | Clears the **System Output** window. |

Press Ctrl+Q, or select **(exit)**, to stop the client. Stop the server with Ctrl+C; it also writes its log to `Orders.Server/logs`.
