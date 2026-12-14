using System.Globalization;
using Microsoft.EntityFrameworkCore;
using SchoolTrack.Application.Common.Interfaces;
using SchoolTrack.Application.Features.Routes;
using SchoolTrack.Domain.Constants;
using SchoolTrack.Domain.Entities;
using SchoolTrack.Domain.Interfaces;
using SchoolTrack.Shared.DTOs.Devices;
using SchoolTrack.Shared.DTOs.Routes;

namespace SchoolTrack.Application.Features.Boarding;

public sealed record RecordDriverLiveGpsCommand(
    Guid DriverUserId,
    Guid SchoolId,
    decimal Latitude,
    decimal Longitude,
    decimal? SpeedKmh = null,
    decimal? Heading = null,
    decimal? AccuracyMeters = null);

public sealed class RecordDriverLiveGpsCommandHandler
{
    private readonly IApplicationDbContext _context;
    private readonly IDateTimeProvider _dateTimeProvider;
    private readonly ITrackingBroadcaster _broadcaster;

    public RecordDriverLiveGpsCommandHandler(
        IApplicationDbContext context,
        IDateTimeProvider dateTimeProvider,
        ITrackingBroadcaster broadcaster)
    {
        _context = context;
        _dateTimeProvider = dateTimeProvider;
        _broadcaster = broadcaster;
    }

    public async Task<DriverLiveGpsResponseDto> HandleAsync(
        RecordDriverLiveGpsCommand command,
        CancellationToken cancellationToken = default)
    {
        var utcNow = _dateTimeProvider.UtcNow;

        var driver = await _context.Drivers
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(d => d.UserId == command.DriverUserId && d.SchoolId == command.SchoolId, cancellationToken)
            ?? throw new UnauthorizedAccessException("Driver profile not found.");

        var assignment = await _context.BusAssignments
            .IgnoreQueryFilters()
            .Include(ba => ba.Bus)
            .FirstOrDefaultAsync(ba => ba.SchoolId == command.SchoolId && ba.DriverId == driver.Id && ba.IsCurrent, cancellationToken);

        var bus = assignment?.Bus ?? await _context.Buses
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(b => b.SchoolId == command.SchoolId && b.DriverId == driver.Id && b.IsActive, cancellationToken)
            ?? throw new KeyNotFoundException("No bus assigned to this driver.");

        var activeTrip = await _context.Trips
            .IgnoreQueryFilters()
            .Where(t => t.SchoolId == command.SchoolId && t.BusId == bus.Id &&
                        (t.Status == TripStatuses.Started || t.Status == TripStatuses.InTransit))
            .OrderByDescending(t => t.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);

        var lat = Math.Round(command.Latitude, 7);
        var lng = Math.Round(command.Longitude, 7);
        var speed = Math.Max(0m, Math.Round(command.SpeedKmh ?? 0m, 2));
        var heading = Math.Clamp(Math.Round(command.Heading ?? 0m, 2), 0m, 360m);

        var latest = await _context.LatestBusLocations
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(l => l.BusId == bus.Id, cancellationToken);

        if (latest == null)
        {
            latest = new LatestBusLocation
            {
                Id = Guid.CreateVersion7(),
                SchoolId = command.SchoolId,
                BusId = bus.Id,
                TripId = activeTrip?.Id,
                Latitude = lat,
                Longitude = lng,
                SpeedKmh = speed,
                Heading = heading,
                AccuracyMeters = command.AccuracyMeters,
                IgnitionOn = true,
                IsOnline = true,
                RecordedAt = utcNow
            };
            _context.LatestBusLocations.Add(latest);
        }
        else
        {
            latest.TripId = activeTrip?.Id;
            latest.Latitude = lat;
            latest.Longitude = lng;
            latest.SpeedKmh = speed;
            latest.Heading = heading;
            latest.AccuracyMeters = command.AccuracyMeters;
            latest.IgnitionOn = true;
            latest.IsOnline = true;
            latest.RecordedAt = utcNow;
            latest.UpdatedAt = utcNow;
        }

        _context.LocationLogs.Add(new LocationLog
        {
            Id = Guid.CreateVersion7(),
            SchoolId = command.SchoolId,
            BusId = bus.Id,
            TripId = activeTrip?.Id,
            Latitude = lat,
            Longitude = lng,
            SpeedKmh = speed,
            Heading = heading,
            AccuracyMeters = command.AccuracyMeters,
            IgnitionOn = true,
            RecordedAt = utcNow,
            ReceivedAt = utcNow
        });

        await _context.SaveChangesAsync(cancellationToken);

        await _broadcaster.BroadcastBusLocationAsync(
            new LatestBusLocationDto(
                BusId: bus.Id,
                BusNumber: bus.BusNumber,
                SchoolId: command.SchoolId,
                TripId: activeTrip?.Id,
                TripStatus: activeTrip?.Status,
                Latitude: lat,
                Longitude: lng,
                SpeedKmh: speed,
                Heading: heading,
                Altitude: null,
                AccuracyMeters: command.AccuracyMeters,
                IgnitionOn: true,
                IsOnline: true,
                RecordedAt: utcNow,
                UpdatedAt: utcNow),
            cancellationToken);

        return new DriverLiveGpsResponseDto(true, bus.BusNumber, lat, lng, utcNow);
    }
}

public sealed record OptimizeDriverRemainingRouteCommand(
    Guid DriverUserId,
    Guid SchoolId,
    decimal? CurrentLatitude = null,
    decimal? CurrentLongitude = null,
    string? Shift = null);

/// <summary>
/// Re-orders ONLY the remaining unboarded stops of the authenticated driver's bus
/// starting from the driver's live phone GPS and returning to School, without modifying locked fleet assignments.
/// </summary>
public sealed class OptimizeDriverRemainingRouteCommandHandler
{
    private readonly IApplicationDbContext _context;
    private readonly IRoadMatrixService _roadMatrix;
    private readonly IDateTimeProvider _dateTimeProvider;
    private readonly FleetRoutingSolver _solver = new();

    public OptimizeDriverRemainingRouteCommandHandler(
        IApplicationDbContext context,
        IRoadMatrixService roadMatrix,
        IDateTimeProvider dateTimeProvider)
    {
        _context = context;
        _roadMatrix = roadMatrix;
        _dateTimeProvider = dateTimeProvider;
    }

    public async Task<DriverRemainingRouteDto> HandleAsync(
        OptimizeDriverRemainingRouteCommand command,
        CancellationToken cancellationToken = default)
    {
        var utcNow = _dateTimeProvider.UtcNow;

        var driver = await _context.Drivers
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(d => d.UserId == command.DriverUserId && d.SchoolId == command.SchoolId, cancellationToken)
            ?? throw new UnauthorizedAccessException("Driver profile not found.");

        var assignment = await _context.BusAssignments
            .IgnoreQueryFilters()
            .Include(ba => ba.Bus).ThenInclude(b => b!.PrimaryRoute)
            .FirstOrDefaultAsync(ba => ba.SchoolId == command.SchoolId && ba.DriverId == driver.Id && ba.IsCurrent, cancellationToken);

        var bus = assignment?.Bus ?? await _context.Buses
            .IgnoreQueryFilters()
            .Include(b => b.PrimaryRoute)
            .FirstOrDefaultAsync(b => b.SchoolId == command.SchoolId && b.DriverId == driver.Id && b.IsActive, cancellationToken)
            ?? throw new KeyNotFoundException("No bus assigned to this driver.");

        var school = await _context.Schools.IgnoreQueryFilters().AsNoTracking()
            .FirstOrDefaultAsync(s => s.Id == command.SchoolId, cancellationToken);
        var schoolLat = school?.Latitude ?? 18.5204m;
        var schoolLng = school?.Longitude ?? 73.8567m;

        var activeTrip = await _context.Trips
            .IgnoreQueryFilters()
            .Include(t => t.Route)
            .Where(t => t.SchoolId == command.SchoolId && t.BusId == bus.Id &&
                        (t.Status == TripStatuses.Started || t.Status == TripStatuses.InTransit))
            .OrderByDescending(t => t.CreatedAt)
            .AsNoTracking()
            .FirstOrDefaultAsync(cancellationToken);

        var shift = BoardingSupportHelpers.NormalizeShift(command.Shift ?? activeTrip?.Shift);
        var displayShift = BoardingSupportHelpers.FormatDisplayShift(shift);
        var serviceDate = BoardingSupportHelpers.ResolveSchoolLocalDate(utcNow, school?.TimeZoneId);

        var latestBusLoc = await _context.LatestBusLocations.IgnoreQueryFilters().AsNoTracking()
            .FirstOrDefaultAsync(l => l.BusId == bus.Id, cancellationToken);

        var startLat = command.CurrentLatitude ?? latestBusLoc?.Latitude ?? schoolLat;
        var startLng = command.CurrentLongitude ?? latestBusLoc?.Longitude ?? schoolLng;

        var activeOverrides = await _context.StudentStopOverrides
            .IgnoreQueryFilters()
            .Where(o => o.SchoolId == command.SchoolId &&
                        o.ServiceDate == serviceDate &&
                        o.Shift == shift &&
                        o.IsActive)
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        var overrideByStudent = activeOverrides
            .GroupBy(o => o.StudentId)
            .ToDictionary(g => g.Key, g => g.First());

        var transferredInIds = activeOverrides
            .Where(o => o.TargetBusId == bus.Id && o.OriginalBusId != bus.Id)
            .Select(o => o.StudentId)
            .Distinct()
            .ToList();

        var students = await _context.Students
            .IgnoreQueryFilters()
            .Include(s => s.PrimaryParent)
            .Where(s => s.SchoolId == command.SchoolId && s.IsActive &&
                        (s.BusId == bus.Id || transferredInIds.Contains(s.Id)))
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        var boardedStudentIds = activeTrip != null
            ? (await _context.BoardingEvents.IgnoreQueryFilters()
                .Where(b => b.TripId == activeTrip.Id && b.ScanStatus == BoardingScanTypes.StatusConfirmed)
                .Select(b => b.StudentId)
                .Distinct()
                .ToListAsync(cancellationToken)).ToHashSet()
            : new HashSet<Guid>();

        var stopLookup = await _context.RouteStops.IgnoreQueryFilters()
            .Where(rs => rs.SchoolId == command.SchoolId)
            .AsNoTracking()
            .ToDictionaryAsync(rs => rs.Id, cancellationToken);

        // Collect pending students who still ride THIS bus today
        var remainingClusters = new Dictionary<string, (Guid? StopId, string Name, decimal Lat, decimal Lng, string Source, List<string> Names)>();

        void AddStopCandidate(Student st, bool onlyUnboarded)
        {
            overrideByStudent.TryGetValue(st.Id, out var ov);
            if (ov != null && ov.TargetBusId != bus.Id)
                return; // Transferred out today
            if (onlyUnboarded && boardedStudentIds.Contains(st.Id))
                return;

            decimal lat;
            decimal lng;
            string name;
            string source;
            Guid? stopId;

            if (ov != null)
            {
                lat = ov.StopLatitudeSnapshot;
                lng = ov.StopLongitudeSnapshot;
                name = ov.StopNameSnapshot;
                source = "Override";
                stopId = ov.TargetStopId;
            }
            else if (st.PrimaryParent?.PickupLatitude.HasValue == true && st.PrimaryParent?.PickupLongitude.HasValue == true)
            {
                lat = st.PrimaryParent.PickupLatitude.Value;
                lng = st.PrimaryParent.PickupLongitude.Value;
                name = st.PrimaryParent.PickupLocationLabel
                    ?? (st.AssignedStopId.HasValue && stopLookup.TryGetValue(st.AssignedStopId.Value, out var sFound)
                        ? sFound.StopName
                        : $"{st.FirstName}'s Pickup");
                source = "ParentGPS";
                stopId = st.AssignedStopId;
            }
            else if (st.AssignedStopId.HasValue && stopLookup.TryGetValue(st.AssignedStopId.Value, out var rsFound))
            {
                lat = rsFound.Latitude;
                lng = rsFound.Longitude;
                name = rsFound.StopName;
                source = "RouteStop";
                stopId = rsFound.Id;
            }
            else
            {
                return;
            }

            var key = $"{Math.Round(lat, 4)}:{Math.Round(lng, 4)}";
            if (!remainingClusters.TryGetValue(key, out var entry))
            {
                entry = (stopId, name, lat, lng, source, new List<string>());
                remainingClusters[key] = entry;
            }
            entry.Names.Add(st.FullName);
        }

        foreach (var st in students)
        {
            AddStopCandidate(st, onlyUnboarded: true);
        }

        // If all students already boarded, fall back to full assigned stop list for route awareness
        if (remainingClusters.Count == 0 && bus.RouteId.HasValue)
        {
            foreach (var rs in stopLookup.Values.Where(s => s.RouteId == bus.RouteId.Value).OrderBy(s => s.SequenceOrder))
            {
                var key = $"{Math.Round(rs.Latitude, 4)}:{Math.Round(rs.Longitude, 4)}";
                remainingClusters[key] = (rs.Id, rs.StopName, rs.Latitude, rs.Longitude, "RouteStop", new List<string>());
            }
        }

        var stopList = remainingClusters.Values.ToList();
        // Node 0 = Driver Current GPS, Node 1 = School Depot, Nodes 2.. = Remaining Stops
        var points = new List<GeoPointDto>(2 + stopList.Count)
        {
            new(startLat, startLng),
            new(schoolLat, schoolLng)
        };
        points.AddRange(stopList.Select(s => new GeoPointDto(s.Lat, s.Lng)));

        var matrix = await _roadMatrix.ComputeMatrixAsync(points, cancellationToken);
        var (orderedNodeIndices, _, _) = _solver.SolveSingleBusOpenTsp(matrix.DurationSecondsMatrix, matrix.DistanceMetersMatrix);

        var orderedStops = new List<OptimizedStopVisitDto>(orderedNodeIndices.Count);
        var orderedGeoPoints = new List<GeoPointDto> { new(startLat, startLng) };

        double cumulativeMins = 0;
        double cumulativeKm = 0;
        int prevNode = 0;

        for (int i = 0; i < orderedNodeIndices.Count; i++)
        {
            int nodeIdx = orderedNodeIndices[i];
            var candidate = stopList[nodeIdx - 2];

            cumulativeMins += matrix.DurationSecondsMatrix[prevNode, nodeIdx] / 60.0;
            cumulativeKm += matrix.DistanceMetersMatrix[prevNode, nodeIdx] / 1000.0;

            orderedStops.Add(new OptimizedStopVisitDto(
                StopId: candidate.StopId,
                StopName: candidate.Name,
                SequenceOrder: i + 1,
                Latitude: candidate.Lat,
                Longitude: candidate.Lng,
                EtaMinutesFromStart: Math.Round(cumulativeMins, 1),
                CumulativeDistanceKm: Math.Round(cumulativeKm, 2),
                StudentCount: candidate.Names.Count,
                StudentNames: candidate.Names,
                StopSource: candidate.Source,
                IsCurrentStop: i == 0));

            orderedGeoPoints.Add(new GeoPointDto(candidate.Lat, candidate.Lng));
            prevNode = nodeIdx;
        }

        orderedGeoPoints.Add(new GeoPointDto(schoolLat, schoolLng));
        var pathResult = await _roadMatrix.GetRouteGeometryAsync(orderedGeoPoints, cancellationToken);

        var waypointsParam = orderedStops.Count > 0
            ? "&waypoints=" + string.Join("|", orderedStops.Select(s =>
                $"{s.Latitude.ToString("F6", CultureInfo.InvariantCulture)},{s.Longitude.ToString("F6", CultureInfo.InvariantCulture)}"))
            : string.Empty;

        var mapsUrl = $"https://www.google.com/maps/dir/?api=1&origin={startLat.ToString("F6", CultureInfo.InvariantCulture)},{startLng.ToString("F6", CultureInfo.InvariantCulture)}&destination={schoolLat.ToString("F6", CultureInfo.InvariantCulture)},{schoolLng.ToString("F6", CultureInfo.InvariantCulture)}{waypointsParam}&travelmode=driving";

        return new DriverRemainingRouteDto(
            BusNumber: bus.BusNumber,
            RouteName: activeTrip?.Route?.Name ?? bus.PrimaryRoute?.Name ?? "Assigned Route",
            Shift: displayShift,
            RoutingEngine: matrix.UsedOsrm || pathResult.UsedOsrm
                ? "OSRM Road Matrix + Google OR-Tools"
                : "Google OR-Tools (Haversine Fallback)",
            StartLatitude: startLat,
            StartLongitude: startLng,
            SchoolLatitude: schoolLat,
            SchoolLongitude: schoolLng,
            TotalRemainingDistanceKm: pathResult.TotalDistanceKm,
            TotalRemainingDurationMinutes: pathResult.TotalDurationMinutes,
            GoogleMapsRoundTripUrl: mapsUrl,
            Stops: orderedStops,
            PolylinePoints: pathResult.PolylinePoints);
    }
}
