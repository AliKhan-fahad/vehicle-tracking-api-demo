using System.Collections.Concurrent;
using System.Text.RegularExpressions;

var builder = WebApplication.CreateBuilder(args);
var app = builder.Build();
var positions = new ConcurrentDictionary<string, ConcurrentQueue<Position>>(
    StringComparer.OrdinalIgnoreCase);

app.MapGet("/health", () => Results.Ok(new { status = "ok" }));
app.MapPost("/api/positions", (CreatePosition request) =>
{
    var vehicleId = request.VehicleId?.Trim().ToUpperInvariant() ?? "";
    if (!Regex.IsMatch(vehicleId, "^[A-Z0-9-]{3,32}$") ||
        !double.IsFinite(request.Latitude) || !double.IsFinite(request.Longitude) ||
        request.Latitude is < -90 or > 90 || request.Longitude is < -180 or > 180 ||
        request.RecordedAt > DateTimeOffset.UtcNow.AddMinutes(5))
        return Results.BadRequest(new { error = "Invalid vehicle ID, coordinates, or timestamp." });

    var item = new Position(Guid.NewGuid(), vehicleId, request.Latitude,
        request.Longitude, request.RecordedAt);
    positions.GetOrAdd(vehicleId, _ => new ConcurrentQueue<Position>()).Enqueue(item);
    return Results.Created($"/api/vehicles/{vehicleId}/latest", item);
});

app.MapGet("/api/vehicles/{id}/latest", (string id) =>
{
    if (!positions.TryGetValue(id, out var queue) || queue.IsEmpty) return Results.NotFound();
    return Results.Ok(queue.OrderByDescending(x => x.RecordedAt).First());
});

app.MapGet("/api/vehicles/{id}/history", (string id) =>
{
    if (!positions.TryGetValue(id, out var queue)) return Results.NotFound();
    return Results.Ok(queue.OrderByDescending(x => x.RecordedAt).Take(100));
});

app.MapGet("/api/fleet/summary", (int? staleMinutes) =>
{
    var threshold = staleMinutes ?? 15;
    if (threshold is < 1 or > 1440)
        return Results.BadRequest(new { error = "staleMinutes must be between 1 and 1440." });
    var now = DateTimeOffset.UtcNow;
    var latest = positions.Select(pair => pair.Value.OrderByDescending(x => x.RecordedAt).First())
        .ToArray();
    return Results.Ok(new
    {
        vehicles = latest.Length,
        current = latest.Count(x => now - x.RecordedAt <= TimeSpan.FromMinutes(threshold)),
        stale = latest.Count(x => now - x.RecordedAt > TimeSpan.FromMinutes(threshold)),
        lastPositions = latest
    });
});

app.Run();

record CreatePosition(string? VehicleId, double Latitude, double Longitude,
    DateTimeOffset RecordedAt);
record Position(Guid Id, string VehicleId, double Latitude, double Longitude,
    DateTimeOffset RecordedAt);
