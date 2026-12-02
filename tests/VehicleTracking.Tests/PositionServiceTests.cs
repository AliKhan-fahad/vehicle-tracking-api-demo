using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.DependencyInjection;
using VehicleTracking;

namespace VehicleTracking.Tests;

public class PositionServiceTests
{
    [Fact]
    public async Task Duplicate_event_is_idempotent_but_conflicting_payload_is_rejected()
    {
        await using var fixture = new ServiceFixture();
        var now = DateTimeOffset.UtcNow.AddMinutes(-2);
        var input = new PositionInput("demo-101", "sample-a", "evt-1", 1.0, 2.0, now);

        Assert.True((await fixture.Service.Ingest(input)).Created);
        Assert.False((await fixture.Service.Ingest(input)).Created);
        await Assert.ThrowsAsync<PositionConflictException>(() => fixture.Service.Ingest(
            input with { Latitude = 3.0 }));
        Assert.Single(await fixture.Service.History("DEMO-101"));
    }

    [Fact]
    public async Task Out_of_order_event_does_not_replace_latest_position()
    {
        await using var fixture = new ServiceFixture();
        var now = DateTimeOffset.UtcNow;
        await fixture.Service.Ingest(new("demo-101", "sample-a", "newer", 1, 2, now));
        await fixture.Service.Ingest(new("demo-101", "sample-a", "older", 3, 4, now.AddHours(-1)));

        var latest = await fixture.Service.Latest("demo-101");
        Assert.Equal("NEWER", latest?.EventId);
        Assert.Equal(2, (await fixture.Service.History("demo-101")).Length);
        Assert.Equal(1, (await fixture.Service.Summary(15)).Current);
    }

    [Fact]
    public async Task Validation_rejects_invalid_coordinates()
    {
        await using var fixture = new ServiceFixture();
        await Assert.ThrowsAsync<ArgumentException>(() => fixture.Service.Ingest(new(
            "demo-101", "sample-a", "evt-1", 91, 0, DateTimeOffset.UtcNow)));
    }

    private sealed class ServiceFixture : IAsyncDisposable
    {
        private readonly SqliteConnection _connection = new("Data Source=:memory:");
        private readonly ServiceProvider _services = new ServiceCollection()
            .AddDistributedMemoryCache().BuildServiceProvider();
        private readonly VehicleDbContext _database;

        public ServiceFixture()
        {
            _connection.Open();
            var options = new DbContextOptionsBuilder<VehicleDbContext>().UseSqlite(_connection).Options;
            _database = new VehicleDbContext(options);
            _database.Database.EnsureCreated();
            Service = new PositionService(_database, _services.GetRequiredService<IDistributedCache>());
        }

        public PositionService Service { get; }

        public async ValueTask DisposeAsync()
        {
            await _database.DisposeAsync();
            await _connection.DisposeAsync();
            await _services.DisposeAsync();
        }
    }
}
