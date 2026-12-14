using System.Globalization;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using SchoolTrack.Application.Common.Interfaces;
using SchoolTrack.Shared.DTOs.Routes;

namespace SchoolTrack.Infrastructure.Services;

/// <summary>
/// OSRM HTTP routing client for road distance/travel-time matrices and road geometry,
/// with deterministic Haversine road-factor fallback when offline or rate-limited.
/// </summary>
public sealed class OsrmRoadMatrixService : IRoadMatrixService
{
    private const string DefaultOsrmBase = "https://router.project-osrm.org";
    private const double RoadCircuityFactor = 1.28;
    private const double AverageCitySpeedMetersPerSecond = 28.0 * 1000.0 / 3600.0;

    private readonly HttpClient _http;
    private readonly ILogger<OsrmRoadMatrixService> _logger;

    public OsrmRoadMatrixService(HttpClient http, ILogger<OsrmRoadMatrixService> logger)
    {
        _http = http;
        _logger = logger;
    }

    public async Task<RoadMatrixResult> ComputeMatrixAsync(
        IReadOnlyList<GeoPointDto> points,
        CancellationToken cancellationToken = default)
    {
        var fallback = BuildHaversineMatrix(points);
        if (points.Count < 2)
            return fallback;

        try
        {
            var coords = FormatCoords(points);
            var url = $"{DefaultOsrmBase}/table/v1/driving/{coords}?annotations=duration,distance";
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            cts.CancelAfter(TimeSpan.FromSeconds(5));

            var json = await _http.GetStringAsync(url, cts.Token);
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;

            if (!root.TryGetProperty("code", out var codeEl) || codeEl.GetString() != "Ok")
                return fallback;

            if (!root.TryGetProperty("durations", out var durEl) || !root.TryGetProperty("distances", out var distEl))
                return fallback;

            var n = points.Count;
            var durations = new long[n, n];
            var distances = new long[n, n];

            for (int i = 0; i < n; i++)
            {
                var dRow = durEl[i];
                var mRow = distEl[i];
                for (int j = 0; j < n; j++)
                {
                    if (i == j)
                    {
                        durations[i, j] = 0;
                        distances[i, j] = 0;
                        continue;
                    }

                    durations[i, j] = dRow[j].ValueKind == JsonValueKind.Number
                        ? Math.Max(1L, (long)Math.Round(dRow[j].GetDouble()))
                        : fallback.DurationSecondsMatrix[i, j];

                    distances[i, j] = mRow[j].ValueKind == JsonValueKind.Number
                        ? Math.Max(1L, (long)Math.Round(mRow[j].GetDouble()))
                        : fallback.DistanceMetersMatrix[i, j];
                }
            }

            return new RoadMatrixResult(durations, distances, UsedOsrm: true);
        }
        catch (Exception ex)
        {
            _logger.LogInformation(ex, "OSRM /table fallback to Haversine road-factor matrix for {Count} points.", points.Count);
            return fallback;
        }
    }

    public async Task<RoadPathResult> GetRouteGeometryAsync(
        IReadOnlyList<GeoPointDto> orderedPoints,
        CancellationToken cancellationToken = default)
    {
        if (orderedPoints.Count < 2)
            return new RoadPathResult(0, 0, orderedPoints, UsedOsrm: false);

        var fallback = BuildFallbackPath(orderedPoints);

        try
        {
            var coords = FormatCoords(orderedPoints);
            var url = $"{DefaultOsrmBase}/route/v1/driving/{coords}?overview=full&geometries=geojson";
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            cts.CancelAfter(TimeSpan.FromSeconds(5));

            var json = await _http.GetStringAsync(url, cts.Token);
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;

            if (!root.TryGetProperty("code", out var codeEl) || codeEl.GetString() != "Ok")
                return fallback;

            var route = root.GetProperty("routes")[0];
            var distanceKm = Math.Round(route.GetProperty("distance").GetDouble() / 1000.0, 2);
            var durationMinutes = Math.Round(route.GetProperty("duration").GetDouble() / 60.0, 1);

            var coordsArr = route.GetProperty("geometry").GetProperty("coordinates");
            var poly = new List<GeoPointDto>(coordsArr.GetArrayLength());
            foreach (var pt in coordsArr.EnumerateArray())
            {
                var lng = pt[0].GetDecimal();
                var lat = pt[1].GetDecimal();
                poly.Add(new GeoPointDto(lat, lng));
            }

            return new RoadPathResult(distanceKm, durationMinutes, poly.Count >= 2 ? poly : orderedPoints, UsedOsrm: true);
        }
        catch (Exception ex)
        {
            _logger.LogInformation(ex, "OSRM /route geometry fallback to stop-to-stop polyline.");
            return fallback;
        }
    }

    private static string FormatCoords(IReadOnlyList<GeoPointDto> points) =>
        string.Join(';', points.Select(p =>
            $"{p.Longitude.ToString("F6", CultureInfo.InvariantCulture)},{p.Latitude.ToString("F6", CultureInfo.InvariantCulture)}"));

    private static RoadMatrixResult BuildHaversineMatrix(IReadOnlyList<GeoPointDto> points)
    {
        var n = points.Count;
        var durations = new long[n, n];
        var distances = new long[n, n];

        for (int i = 0; i < n; i++)
        {
            for (int j = 0; j < n; j++)
            {
                if (i == j) continue;
                var meters = HaversineMeters(points[i], points[j]) * RoadCircuityFactor;
                var distLong = Math.Max(10L, (long)Math.Round(meters));
                var durLong = Math.Max(15L, (long)Math.Round(meters / AverageCitySpeedMetersPerSecond));
                distances[i, j] = distLong;
                durations[i, j] = durLong;
            }
        }

        return new RoadMatrixResult(durations, distances, UsedOsrm: false);
    }

    private static RoadPathResult BuildFallbackPath(IReadOnlyList<GeoPointDto> orderedPoints)
    {
        double totalMeters = 0;
        for (int i = 0; i < orderedPoints.Count - 1; i++)
        {
            totalMeters += HaversineMeters(orderedPoints[i], orderedPoints[i + 1]) * RoadCircuityFactor;
        }

        var km = Math.Round(totalMeters / 1000.0, 2);
        var mins = Math.Round((totalMeters / AverageCitySpeedMetersPerSecond) / 60.0, 1);
        return new RoadPathResult(km, mins, orderedPoints, UsedOsrm: false);
    }

    public static double HaversineMeters(GeoPointDto a, GeoPointDto b)
    {
        const double R = 6371000.0;
        var lat1 = (double)a.Latitude * Math.PI / 180.0;
        var lat2 = (double)b.Latitude * Math.PI / 180.0;
        var dLat = ((double)b.Latitude - (double)a.Latitude) * Math.PI / 180.0;
        var dLng = ((double)b.Longitude - (double)a.Longitude) * Math.PI / 180.0;
        var sinLat = Math.Sin(dLat / 2.0);
        var sinLng = Math.Sin(dLng / 2.0);
        var h = sinLat * sinLat + Math.Cos(lat1) * Math.Cos(lat2) * sinLng * sinLng;
        var c = 2.0 * Math.Atan2(Math.Sqrt(h), Math.Sqrt(Math.Max(0.0, 1.0 - h)));
        return R * c;
    }
}
