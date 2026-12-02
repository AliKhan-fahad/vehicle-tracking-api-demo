using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Distributed;

namespace VehicleTracking;

public sealed record PositionInput(string? VehicleId, string? Provider, string? EventId,
    double Latitude, double Longitude, DateTimeOffset RecordedAt);
public sealed record PositionView(string VehicleId, string Provider, string EventId,
    double Latitude, double Longitude, DateTimeOffset RecordedAt, DateTimeOffset ReceivedAt);
public sealed record IngestResult(bool Created, PositionView Position);
public sealed record FleetSummary(int Vehicles, int Current, int Stale, int StaleMinutes);
public sealed class PositionConflictException(string message) : Exception(message);

public sealed class PositionService(VehicleDbContext database, IDistributedCache cache)
{
    private const string DefaultSummaryCacheKey = "vehicle-demo:fleet-summary-15";

    public async Task<IngestResult> Ingest(PositionInput input, CancellationToken cancellationToken = default)
    {
        var vehicleId = Normalize(input.VehicleId, 32, "vehicle ID");
        var provider = Normalize(input.Provider, 40, "provider");
        var eventId = Normalize(input.EventId, 80, "event ID");
        if (!double.IsFinite(input.Latitude) || !double.IsFinite(input.Longitude) ||
            input.Latitude is < -90 or > 90 || input.Longitude is < -180 or > 180 ||
            input.RecordedAt == default || input.RecordedAt > DateTimeOffset.UtcNow.AddMinutes(5))
            throw new ArgumentException("Coordinates or recorded timestamp are invalid.");

        var existing = await database.Positions.AsNoTracking()
            .FirstOrDefaultAsync(x => x.Provider == provider && x.EventId == eventId, cancellationToken);
        if (existing is not null) return DuplicateResult(existing, vehicleId, input);

        var entity = new PositionEntity
        {
            VehicleId = vehicleId,
            Provider = provider,
            EventId = eventId,
            Latitude = input.Latitude,
            Longitude = input.Longitude,
            RecordedAtUnixMilliseconds = input.RecordedAt.ToUnixTimeMilliseconds(),
            ReceivedAtUnixMilliseconds = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()
        };
        database.Positions.Add(entity);
        try
        {
            await database.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            database.Entry(entity).State = EntityState.Detached;
            existing = await database.Positions.AsNoTracking()
                .FirstOrDefaultAsync(x => x.Provider == provider && x.EventId == eventId, cancellationToken);
            if (existing is null) throw;
            return DuplicateResult(existing, vehicleId, input);
        }

        await cache.RemoveAsync(DefaultSummaryCacheKey, cancellationToken);
        return new(true, ToView(entity));
    }

    public async Task<PositionView?> Latest(string vehicleId, CancellationToken cancellationToken = default)
    {
        var normalized = vehicleId.Trim().ToUpperInvariant();
        var entity = await database.Positions.AsNoTracking().Where(x => x.VehicleId == normalized)
            .OrderByDescending(x => x.RecordedAtUnixMilliseconds).ThenByDescending(x => x.Id)
            .FirstOrDefaultAsync(cancellationToken);
        return entity is null ? null : ToView(entity);
    }

    public async Task<PositionView[]> History(string vehicleId, CancellationToken cancellationToken = default)
    {
        var normalized = vehicleId.Trim().ToUpperInvariant();
        var entities = await database.Positions.AsNoTracking().Where(x => x.VehicleId == normalized)
            .OrderByDescending(x => x.RecordedAtUnixMilliseconds).ThenByDescending(x => x.Id)
            .Take(100).ToArrayAsync(cancellationToken);
        return [.. entities.Select(ToView)];
    }

    public async Task<FleetSummary> Summary(int staleMinutes, CancellationToken cancellationToken = default)
    {
        if (staleMinutes == 15)
        {
            var cached = await cache.GetStringAsync(DefaultSummaryCacheKey, cancellationToken);
            if (cached is not null)
                return JsonSerializer.Deserialize<FleetSummary>(cached)!;
        }

        var latestTimes = await database.Positions.AsNoTracking().GroupBy(x => x.VehicleId)
            .Select(group => group.Max(x => x.RecordedAtUnixMilliseconds))
            .ToArrayAsync(cancellationToken);
        var cutoff = DateTimeOffset.UtcNow.AddMinutes(-staleMinutes).ToUnixTimeMilliseconds();
        var current = latestTimes.Count(x => x >= cutoff);
        var result = new FleetSummary(latestTimes.Length, current, latestTimes.Length - current, staleMinutes);
        if (staleMinutes == 15)
            await cache.SetStringAsync(DefaultSummaryCacheKey, JsonSerializer.Serialize(result),
                new DistributedCacheEntryOptions { AbsoluteExpirationRelativeToNow = TimeSpan.FromSeconds(15) },
                cancellationToken);
        return result;
    }

    private static string Normalize(string? value, int maxLength, string field)
    {
        var normalized = value?.Trim().ToUpperInvariant() ?? "";
        if (normalized.Length is < 2 or > 80 || normalized.Length > maxLength ||
            !Regex.IsMatch(normalized, "^[A-Z0-9-]+$"))
            throw new ArgumentException($"Invalid {field}; use 2-{maxLength} letters, numbers, or hyphens.");
        return normalized;
    }

    private static PositionView ToView(PositionEntity x) => new(x.VehicleId, x.Provider, x.EventId,
        x.Latitude, x.Longitude,
        DateTimeOffset.FromUnixTimeMilliseconds(x.RecordedAtUnixMilliseconds),
        DateTimeOffset.FromUnixTimeMilliseconds(x.ReceivedAtUnixMilliseconds));

    private static IngestResult DuplicateResult(PositionEntity existing, string vehicleId, PositionInput input)
    {
        if (existing.VehicleId != vehicleId || existing.Latitude != input.Latitude ||
            existing.Longitude != input.Longitude ||
            existing.RecordedAtUnixMilliseconds != input.RecordedAt.ToUnixTimeMilliseconds())
            throw new PositionConflictException("Provider and event ID already exist with different data.");
        return new(false, ToView(existing));
    }
}
