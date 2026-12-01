# Vehicle Tracking API Demo

An original ASP.NET Core API for fictional vehicle positions. It accepts location updates, returns the latest position and recent history, and flags stale data.

## Run

Requires .NET 9 SDK. Run dotnet run from this folder.

## API

| Method | Route | Purpose |
| --- | --- | --- |
| GET | /health | Health check |
| POST | /api/positions | Ingest a fictional position |
| GET | /api/vehicles/{id}/latest | Read the most recent position |
| GET | /api/vehicles/{id}/history | Read up to 100 recent positions |
| GET | /api/fleet/summary?staleMinutes=15 | Count current and stale vehicles |

Example request: {"vehicleId":"UNIT-101","latitude":0.5,"longitude":0.5,"recordedAt":"2026-01-01T10:00:00Z"}. Use a current timestamp when trying the stale-data calculation.

The API stores data in memory and resets when the process stops.

## Scope

Written from scratch with fictional identifiers and locations. It contains no employer code, actual vehicle data, routes, or credentials.
