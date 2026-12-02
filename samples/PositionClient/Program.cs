using Grpc.Net.Client;
using VehicleTracking.Grpc;

var vehicleId = args.ElementAtOrDefault(0) ?? "DEMO-101";
using var channel = GrpcChannel.ForAddress("http://localhost:5091");
var client = new PositionQuery.PositionQueryClient(channel);
var result = await client.GetLatestAsync(new LatestRequest { VehicleId = vehicleId });
Console.WriteLine(result.Found
    ? $"{result.VehicleId}: {result.Latitude}, {result.Longitude} at {result.RecordedAt} ({result.Provider})"
    : $"No position found for {vehicleId}.");
