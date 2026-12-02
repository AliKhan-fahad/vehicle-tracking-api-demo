using Grpc.Core;
using VehicleTracking.Grpc;

namespace VehicleTracking;

public sealed class PositionQueryService(PositionService service) : PositionQuery.PositionQueryBase
{
    public override async Task<LatestReply> GetLatest(LatestRequest request, ServerCallContext context)
    {
        var position = await service.Latest(request.VehicleId, context.CancellationToken);
        if (position is null) return new LatestReply { Found = false };
        return new LatestReply
        {
            Found = true,
            VehicleId = position.VehicleId,
            Latitude = position.Latitude,
            Longitude = position.Longitude,
            RecordedAt = position.RecordedAt.ToString("O"),
            Provider = position.Provider
        };
    }
}
