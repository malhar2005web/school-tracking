using Microsoft.EntityFrameworkCore;
using SchoolTrack.Application.Common.Interfaces;
using SchoolTrack.Application.Features.Boarding;
using SchoolTrack.Domain.Constants;
using SchoolTrack.Domain.Interfaces;
using SchoolTrack.Shared.DTOs.Routes;

namespace SchoolTrack.Application.Features.Parents;

public sealed record GetParentPickupLocationQuery(Guid ParentUserId, Guid SchoolId);

public sealed class GetParentPickupLocationQueryHandler
{
    private readonly IApplicationDbContext _context;

    public GetParentPickupLocationQueryHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<ParentPickupLocationDto> HandleAsync(
        GetParentPickupLocationQuery query,
        CancellationToken cancellationToken = default)
    {
        var parent = await _context.Parents
            .IgnoreQueryFilters()
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.UserId == query.ParentUserId && p.SchoolId == query.SchoolId, cancellationToken)
            ?? throw new UnauthorizedAccessException("Parent profile not found.");

        return new ParentPickupLocationDto(
            parent.PickupLatitude,
            parent.PickupLongitude,
            parent.PickupLocationLabel,
            parent.PickupLocationUpdatedAt);
    }
}

public sealed record UpdateParentPickupLocationCommand(
    Guid ParentUserId,
    Guid SchoolId,
    decimal Latitude,
    decimal Longitude,
    string? Label = null);

public sealed class UpdateParentPickupLocationCommandHandler
{
    private readonly IApplicationDbContext _context;
    private readonly IDateTimeProvider _dateTimeProvider;

    public UpdateParentPickupLocationCommandHandler(
        IApplicationDbContext context,
        IDateTimeProvider dateTimeProvider)
    {
        _context = context;
        _dateTimeProvider = dateTimeProvider;
    }

    public async Task<ParentPickupLocationDto> HandleAsync(
        UpdateParentPickupLocationCommand command,
        CancellationToken cancellationToken = default)
    {
        if (command.Latitude < -90m || command.Latitude > 90m ||
            command.Longitude < -180m || command.Longitude > 180m)
        {
            throw new ArgumentOutOfRangeException(nameof(command), "Latitude/Longitude coordinates are out of range.");
        }

        var parent = await _context.Parents
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(p => p.UserId == command.ParentUserId && p.SchoolId == command.SchoolId, cancellationToken)
            ?? throw new UnauthorizedAccessException("Parent profile not found.");

        var utcNow = _dateTimeProvider.UtcNow;
        parent.PickupLatitude = Math.Round(command.Latitude, 7);
        parent.PickupLongitude = Math.Round(command.Longitude, 7);
        parent.PickupLocationLabel = string.IsNullOrWhiteSpace(command.Label)
            ? $"Phone GPS ({parent.PickupLatitude:F4}, {parent.PickupLongitude:F4})"
            : command.Label.Trim();
        parent.PickupLocationUpdatedAt = utcNow;
        parent.UpdatedAt = utcNow;

        await _context.SaveChangesAsync(cancellationToken);

        return new ParentPickupLocationDto(
            parent.PickupLatitude,
            parent.PickupLongitude,
            parent.PickupLocationLabel,
            parent.PickupLocationUpdatedAt);
    }
}

public sealed record GetParentChildLiveTripQuery(
    Guid ParentUserId,
    Guid SchoolId,
    Guid StudentId,
    string Shift = "Morning");

public sealed class GetParentChildLiveTripQueryHandler
{
    private readonly IApplicationDbContext _context;
    private readonly IDateTimeProvider _dateTimeProvider;

    public GetParentChildLiveTripQueryHandler(
        IApplicationDbContext context,
        IDateTimeProvider dateTimeProvider)
    {
        _context = context;
        _dateTimeProvider = dateTimeProvider;
    }

    public async Task<ParentChildLiveTripDto> HandleAsync(
        GetParentChildLiveTripQuery query,
        CancellationToken cancellationToken = default)
    {
        var utcNow = _dateTimeProvider.UtcNow;

        var parent = await _context.Parents
            .IgnoreQueryFilters()
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.UserId == query.ParentUserId && p.SchoolId == query.SchoolId, cancellationToken)
            ?? throw new UnauthorizedAccessException("Parent profile not found.");

        var student = await _context.Students
            .IgnoreQueryFilters()
            .Include(s => s.AssignedBus).ThenInclude(b => b!.PrimaryRoute)
            .Include(s => s.ParentLinks)
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.Id == query.StudentId && s.SchoolId == query.SchoolId && s.IsActive, cancellationToken)
            ?? throw new KeyNotFoundException("Student not found.");

        var isLinked = student.ParentId == parent.Id || student.ParentLinks.Any(pl => pl.ParentId == parent.Id);
        if (!isLinked)
            throw new UnauthorizedAccessException("Not authorized to view this child's live trip.");

        var school = await _context.Schools
            .IgnoreQueryFilters()
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.Id == query.SchoolId, cancellationToken);

        var serviceDate = BoardingSupportHelpers.ResolveSchoolLocalDate(utcNow, school?.TimeZoneId);
        var normalizedShift = BoardingSupportHelpers.NormalizeShift(query.Shift);
        var activeOverride = await BoardingSupportHelpers.GetActiveStopOverrideAsync(
            _context, query.SchoolId, student.Id, serviceDate, normalizedShift, cancellationToken);

        var effectiveBus = activeOverride?.TargetBus ?? student.AssignedBus;
        var driverMap = await BoardingSupportHelpers.ResolveBusDriversMapAsync(_context, query.SchoolId, cancellationToken);
        var driverInfo = effectiveBus != null && driverMap.TryGetValue(effectiveBus.Id, out var contact)
            ? contact
            : new BoardingSupportHelpers.BusDriverContact(Guid.Empty, "Assigned Driver", string.Empty);

        var activeTrip = effectiveBus != null
            ? await _context.Trips
                .IgnoreQueryFilters()
                .Include(t => t.Route)
                .Where(t => t.SchoolId == query.SchoolId && t.BusId == effectiveBus.Id &&
                            (t.Status == TripStatuses.Started || t.Status == TripStatuses.InTransit))
                .OrderByDescending(t => t.CreatedAt)
                .AsNoTracking()
                .FirstOrDefaultAsync(cancellationToken)
            : null;

        var routeId = activeOverride?.TargetRouteId ?? activeTrip?.RouteId ?? effectiveBus?.RouteId ?? student.AssignedRouteId;
        var routeStops = routeId.HasValue
            ? await _context.RouteStops
                .IgnoreQueryFilters()
                .Where(rs => rs.SchoolId == query.SchoolId && rs.RouteId == routeId.Value)
                .OrderBy(rs => rs.SequenceOrder)
                .AsNoTracking()
                .ToListAsync(cancellationToken)
            : new List<Domain.Entities.RouteStop>();

        var latestLoc = effectiveBus != null
            ? await _context.LatestBusLocations
                .IgnoreQueryFilters()
                .AsNoTracking()
                .FirstOrDefaultAsync(l => l.BusId == effectiveBus.Id, cancellationToken)
            : null;

        var confirmedEvent = activeTrip != null
            ? await _context.BoardingEvents
                .IgnoreQueryFilters()
                .Where(be => be.TripId == activeTrip.Id &&
                             be.StudentId == student.Id &&
                             be.ScanStatus == BoardingScanTypes.StatusConfirmed)
                .OrderByDescending(be => be.ScannedAt)
                .AsNoTracking()
                .FirstOrDefaultAsync(cancellationToken)
            : null;

        var boardingStatus = confirmedEvent == null
            ? "NOT_BOARDED"
            : (confirmedEvent.EventType == BoardingScanTypes.EventDropping ? "DROPPED_OFF" : "BOARDED");

        var hasParentGps = parent.PickupLatitude.HasValue && parent.PickupLongitude.HasValue;
        var childStop = activeOverride?.TargetStop
            ?? routeStops.FirstOrDefault(rs => rs.Id == student.AssignedStopId)
            ?? routeStops.FirstOrDefault();

        decimal childStopLat;
        decimal childStopLng;
        string childStopName;
        if (activeOverride != null)
        {
            childStopLat = activeOverride.StopLatitudeSnapshot;
            childStopLng = activeOverride.StopLongitudeSnapshot;
            childStopName = activeOverride.StopNameSnapshot;
        }
        else if (hasParentGps)
        {
            childStopLat = parent.PickupLatitude!.Value;
            childStopLng = parent.PickupLongitude!.Value;
            var rawLabel = parent.PickupLocationLabel?.Trim();
            childStopName = string.IsNullOrWhiteSpace(rawLabel) || rawLabel.Equals("Home Phone GPS", StringComparison.OrdinalIgnoreCase)
                ? $"Home GPS ({childStopLat:F5}, {childStopLng:F5})"
                : (rawLabel.Contains('(') ? rawLabel : $"{rawLabel} ({childStopLat:F5}, {childStopLng:F5})");
        }
        else
        {
            childStopLat = childStop?.Latitude ?? school?.Latitude ?? 18.5204m;
            childStopLng = childStop?.Longitude ?? school?.Longitude ?? 73.8567m;
            childStopName = childStop?.StopName ?? "Assigned Pickup Stop";
        }
        var childStopSeq = activeOverride?.StopSequenceSnapshot ?? childStop?.SequenceOrder ?? 1;

        double? distToChildKm = latestLoc != null
            ? Math.Round(HaversineKm((double)latestLoc.Latitude, (double)latestLoc.Longitude, (double)childStopLat, (double)childStopLng), 2)
            : null;
        int? etaMins = distToChildKm.HasValue
            ? Math.Max(1, (int)Math.Ceiling((distToChildKm.Value / 25.0) * 60.0))
            : null;

        var stopProgress = routeStops.Select(rs =>
        {
            double? distKm = latestLoc != null
                ? Math.Round(HaversineKm((double)latestLoc.Latitude, (double)latestLoc.Longitude, (double)rs.Latitude, (double)rs.Longitude), 2)
                : null;
            return new ParentChildStopProgressDto(
                rs.SequenceOrder,
                rs.StopName,
                rs.Latitude,
                rs.Longitude,
                IsCompleted: boardingStatus == "BOARDED" && rs.SequenceOrder <= childStopSeq,
                IsCurrentNext: boardingStatus == "NOT_BOARDED" && rs.SequenceOrder == childStopSeq,
                IsChildStop: rs.SequenceOrder == childStopSeq,
                DistanceFromBusKm: distKm);
        }).ToList();

        return new ParentChildLiveTripDto(
            StudentId: student.Id,
            StudentName: student.FullName,
            BusNumber: effectiveBus?.BusNumber ?? "Bus 01",
            RouteName: activeTrip?.Route?.Name ?? effectiveBus?.PrimaryRoute?.Name ?? "Assigned Route",
            DriverName: driverInfo.DriverName,
            DriverPhone: driverInfo.DriverPhone,
            Shift: BoardingSupportHelpers.FormatDisplayShift(activeTrip?.Shift ?? query.Shift),
            TripStatus: activeTrip?.Status ?? "Scheduled",
            BoardingStatus: boardingStatus,
            BusLatitude: latestLoc?.Latitude,
            BusLongitude: latestLoc?.Longitude,
            SpeedKmh: latestLoc?.SpeedKmh ?? 0m,
            BusLastUpdatedUtc: latestLoc?.RecordedAt,
            ChildStopName: childStopName,
            ChildStopSequence: childStopSeq,
            ChildStopLatitude: childStopLat,
            ChildStopLongitude: childStopLng,
            DistanceToChildStopKm: distToChildKm,
            EstimatedMinutesAway: etaMins,
            Stops: stopProgress,
            IsStopOverrideActive: activeOverride != null,
            OverrideNote: activeOverride != null
                ? $"Today's Override: {effectiveBus?.BusNumber} • Stop #{childStopSeq} {childStopName}"
                : null);
    }

    private static double HaversineKm(double lat1, double lon1, double lat2, double lon2)
    {
        const double R = 6371.0;
        var dLat = (lat2 - lat1) * Math.PI / 180.0;
        var dLon = (lon2 - lon1) * Math.PI / 180.0;
        var a = Math.Sin(dLat / 2) * Math.Sin(dLat / 2) +
                Math.Cos(lat1 * Math.PI / 180.0) * Math.Cos(lat2 * Math.PI / 180.0) *
                Math.Sin(dLon / 2) * Math.Sin(dLon / 2);
        return R * 2.0 * Math.Atan2(Math.Sqrt(a), Math.Sqrt(Math.Max(0.0, 1.0 - a)));
    }
}
