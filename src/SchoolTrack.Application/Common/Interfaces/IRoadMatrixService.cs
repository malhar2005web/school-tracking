using SchoolTrack.Shared.DTOs.Routes;

namespace SchoolTrack.Application.Common.Interfaces;

public sealed record RoadMatrixResult(
    long[,] DurationSecondsMatrix,
    long[,] DistanceMetersMatrix,
    bool UsedOsrm);

public sealed record RoadPathResult(
    double TotalDistanceKm,
    double TotalDurationMinutes,
    IReadOnlyList<GeoPointDto> PolylinePoints,
    bool UsedOsrm);

/// <summary>
/// Computes road travel-time/distance matrices and route geometries via OSRM with a Haversine urban fallback.
/// </summary>
public interface IRoadMatrixService
{
    Task<RoadMatrixResult> ComputeMatrixAsync(
        IReadOnlyList<GeoPointDto> points,
        CancellationToken cancellationToken = default);

    Task<RoadPathResult> GetRouteGeometryAsync(
        IReadOnlyList<GeoPointDto> orderedPoints,
        CancellationToken cancellationToken = default);
}
