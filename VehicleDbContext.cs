using Microsoft.EntityFrameworkCore;

namespace VehicleTracking;

public sealed class VehicleDbContext(DbContextOptions<VehicleDbContext> options) : DbContext(options)
{
    public DbSet<PositionEntity> Positions => Set<PositionEntity>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        var position = modelBuilder.Entity<PositionEntity>();
        position.HasKey(x => x.Id);
        position.Property(x => x.VehicleId).HasMaxLength(32).IsRequired();
        position.Property(x => x.Provider).HasMaxLength(40).IsRequired();
        position.Property(x => x.EventId).HasMaxLength(80).IsRequired();
        position.HasIndex(x => new { x.Provider, x.EventId }).IsUnique();
        position.HasIndex(x => new { x.VehicleId, x.RecordedAtUnixMilliseconds });
    }
}

public sealed class PositionEntity
{
    public long Id { get; set; }
    public required string VehicleId { get; set; }
    public required string Provider { get; set; }
    public required string EventId { get; set; }
    public double Latitude { get; set; }
    public double Longitude { get; set; }
    public long RecordedAtUnixMilliseconds { get; set; }
    public long ReceivedAtUnixMilliseconds { get; set; }
}
