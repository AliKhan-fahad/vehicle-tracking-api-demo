# Vehicle Tracking API & gRPC Demo

A runnable, original .NET 9 service for ingesting fictional vehicle positions and serving fleet views. It demonstrates provider event idempotency, out-of-order telemetry, SQL persistence, a short-lived Redis dashboard cache, and a gRPC read contract.

> **Independent portfolio work.** My SIEHS experience includes vehicle ingestion and ambulance tracking APIs. This sample uses invented provider and vehicle IDs and coordinates. It does not contain SIEHS code, provider schemas, credentials, routes, or fleet data.

**Professional context:** My tracking work includes .NET 8 Web APIs and worker-style ingestion, SQL Server storage, provider integration, latest-location queries, and operational dashboards. The demo uses a made-up provider event contract and demonstrates the storage and query rules with an optional Redis cache and gRPC read endpoint.

## Implemented architecture

```mermaid
flowchart LR
  Provider[Sample event producer] -->|REST ingest| API[ASP.NET Core]
  Consumer[Dashboard client] -->|REST or gRPC read| API
  API --> Service[PositionService rules]
  Service --> EF[EF Core]
  EF --> DB[(SQLite default / SQL Server option)]
  Service --> Cache[(Memory default / Redis option)]
```

| Concern | Code and decision |
| --- | --- |
| REST and gRPC | `Program.cs`, `PositionQueryService.cs`, `Protos/positions.proto` |
| Persistence | EF Core with SQLite for zero-setup runs; SQL Server provider when configured |
| Cache | Distributed cache abstraction, Redis when configured; only the 15-minute dashboard summary is cached for 15 seconds |
| Data integrity | Unique `(Provider, EventId)` database index plus conflict check for changed duplicate payloads |
| Latest position | SQL query ordered by **event time**, not arrival time; late events remain in history |
| History | Last 100 positions by event time |
| Tests | SQLite in-memory tests for idempotency, conflict, out-of-order delivery, and validation |

This repository runs as **one service with two transports**. The gRPC contract is suitable for a separate internal consumer, but this demo does not claim to implement a distributed microservice platform or a live provider integration.

## Run locally

Requires the .NET 9 SDK. SQLite and in-process caching work without Docker or credentials.

```bash
dotnet run
dotnet test tests/VehicleTracking.Tests/VehicleTracking.Tests.csproj
```

REST listens at `http://localhost:5090`; plaintext HTTP/2 gRPC listens at `localhost:5091`. The SQLite file is local and ignored by Git.

```http
POST http://localhost:5090/api/positions
Content-Type: application/json

{"vehicleId":"DEMO-101","provider":"SAMPLE-A","eventId":"EVENT-001","latitude":1.25,"longitude":2.5,"recordedAt":"2026-12-02T09:00:00Z"}
```

Use a recent timestamp when testing the dashboard. Endpoints: `GET /api/vehicles/{id}/latest`, `GET /api/vehicles/{id}/history`, and `GET /api/fleet/summary?staleMinutes=15`. The `GetLatest` gRPC method is defined in [`Protos/positions.proto`](Protos/positions.proto). With `grpcurl` installed:

The included C# client exercises the same gRPC contract after the API is running:

```bash
dotnet run --project samples/PositionClient -- DEMO-101
```

Alternatively, with `grpcurl` installed:

```bash
grpcurl -plaintext -import-path Protos -proto positions.proto -d '{"vehicleId":"DEMO-101"}' localhost:5091 vehicletracking.PositionQuery/GetLatest
```

## Optional SQL Server and Redis

For SQL Server, create a database dedicated to this demo, review and run [`scripts/schema.sql`](scripts/schema.sql) manually in that database, then set `VEHICLE_SQLSERVER_CONNECTION` to its connection string. For Redis, set `REDIS_CONNECTION` to a local Redis instance. The application never creates a SQL Server database; without these settings it uses SQLite and memory cache.

No passwords or service endpoints belong in the repository. For production use, add authenticated provider access, migrations, secrets management, rate limits, structured telemetry, retries, and explicit cache invalidation across multiple service instances. The dashboard cache is eventually consistent for up to 15 seconds; latest-position reads always query SQL.
