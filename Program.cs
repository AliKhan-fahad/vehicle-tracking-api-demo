using Microsoft.EntityFrameworkCore;
using VehicleTracking;

var builder = WebApplication.CreateBuilder(args);
var sqlServer = builder.Configuration["VEHICLE_SQLSERVER_CONNECTION"];
builder.Services.AddDbContext<VehicleDbContext>(options =>
{
    if (string.IsNullOrWhiteSpace(sqlServer))
        options.UseSqlite("Data Source=vehicle-demo.db");
    else
        options.UseSqlServer(sqlServer);
});
var redis = builder.Configuration["REDIS_CONNECTION"];
if (string.IsNullOrWhiteSpace(redis))
    builder.Services.AddDistributedMemoryCache();
else
    builder.Services.AddStackExchangeRedisCache(options => options.Configuration = redis);
builder.Services.AddScoped<PositionService>();
builder.Services.AddGrpc();

var app = builder.Build();
using (var scope = app.Services.CreateScope())
{
    var database = scope.ServiceProvider.GetRequiredService<VehicleDbContext>();
    if (database.Database.IsSqlite()) database.Database.EnsureCreated();
}

app.MapGet("/health", () => Results.Ok(new { status = "ok", storage =
    string.IsNullOrWhiteSpace(sqlServer) ? "sqlite" : "sql-server",
    cache = string.IsNullOrWhiteSpace(redis) ? "memory" : "redis" }));

app.MapPost("/api/positions", async (PositionInput input, PositionService service,
    CancellationToken cancellationToken) =>
{
    try
    {
        var result = await service.Ingest(input, cancellationToken);
        return result.Created
            ? Results.Created($"/api/vehicles/{result.Position.VehicleId}/latest", result)
            : Results.Ok(result);
    }
    catch (ArgumentException error) { return Results.BadRequest(new { error = error.Message }); }
    catch (PositionConflictException error) { return Results.Conflict(new { error = error.Message }); }
});

app.MapGet("/api/vehicles/{id}/latest", async (string id, PositionService service,
    CancellationToken cancellationToken) =>
{
    var position = await service.Latest(id, cancellationToken);
    return position is null ? Results.NotFound() : Results.Ok(position);
});

app.MapGet("/api/vehicles/{id}/history", async (string id, PositionService service,
    CancellationToken cancellationToken) =>
    Results.Ok(await service.History(id, cancellationToken)));

app.MapGet("/api/fleet/summary", async (int? staleMinutes, PositionService service,
    CancellationToken cancellationToken) =>
{
    if (staleMinutes is < 1 or > 1440)
        return Results.BadRequest(new { error = "staleMinutes must be between 1 and 1440." });
    return Results.Ok(await service.Summary(staleMinutes ?? 15, cancellationToken));
});

app.MapGrpcService<PositionQueryService>();
app.Run();
