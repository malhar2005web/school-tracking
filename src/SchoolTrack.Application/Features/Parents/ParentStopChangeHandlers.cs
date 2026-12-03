using Microsoft.EntityFrameworkCore;
using SchoolTrack.Application.Common.Interfaces;
using SchoolTrack.Application.Features.Boarding;
using SchoolTrack.Domain.Constants;
using SchoolTrack.Domain.Entities;
using SchoolTrack.Domain.Interfaces;
using SchoolTrack.Shared.DTOs.Boarding;

namespace SchoolTrack.Application.Features.Parents;

public sealed record GetParentStopOptionsQuery(Guid SchoolId);

public sealed class GetParentStopOptionsQueryHandler
{
    private readonly IApplicationDbContext _context;

    public GetParentStopOptionsQueryHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<IReadOnlyList<SchoolBusStopOptionDto>> HandleAsync(
        GetParentStopOptionsQuery query,
        CancellationToken cancellationToken = default)
    {
        var buses = await _context.Buses
            .IgnoreQueryFilters()
            .Where(b => b.SchoolId == query.SchoolId && b.IsActive)
            .OrderBy(b => b.BusNumber)
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        var routes = await _context.Routes
            .IgnoreQueryFilters()
            .Include(r => r.Stops)
            .Where(r => r.SchoolId == query.SchoolId && r.IsActive)
            .AsNoTracking()
            .ToDictionaryAsync(r => r.Id, cancellationToken);

        var activeRouteAssignments = await _context.RouteAssignments
            .IgnoreQueryFilters()
            .Where(ra => ra.SchoolId == query.SchoolId && ra.IsActive)
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        var driverMap = await BoardingSupportHelpers.ResolveBusDriversMapAsync(_context, query.SchoolId, cancellationToken);
        var options = new List<SchoolBusStopOptionDto>();

        foreach (var bus in buses)
        {
            var routeId = bus.RouteId ?? activeRouteAssignments.FirstOrDefault(ra => ra.BusId == bus.Id)?.RouteId;
            if (!routeId.HasValue)
                continue;
            if (!routes.TryGetValue(routeId.Value, out var route))
                continue;

            var driverInfo = driverMap.TryGetValue(bus.Id, out var contact)
                ? contact
                : new BoardingSupportHelpers.BusDriverContact(Guid.Empty, "Assigned Driver", string.Empty);

            foreach (var stop in route.Stops.OrderBy(s => s.SequenceOrder))
            {
                options.Add(new SchoolBusStopOptionDto(
                    BusId: bus.Id,
                    BusNumber: bus.BusNumber,
                    RouteId: route.Id,
                    RouteName: route.Name,
                    StopId: stop.Id,
                    StopName: stop.StopName,
                    StopNumber: stop.SequenceOrder,
                    Latitude: stop.Latitude,
                    Longitude: stop.Longitude,
                    ScheduledOffsetMinutes: stop.ScheduledOffsetMinutes,
                    DriverName: driverInfo.DriverName,
                    DriverPhone: driverInfo.DriverPhone));
            }
        }

        return options;
    }
}

public sealed record ChangeStudentStopCommand(
    Guid ParentUserId,
    Guid SchoolId,
    Guid StudentId,
    Guid TargetStopId,
    string Shift = "Morning",
    string? Reason = null);

public sealed class ChangeStudentStopCommandHandler
{
    private readonly IApplicationDbContext _context;
    private readonly IDateTimeProvider _dateTimeProvider;

    public ChangeStudentStopCommandHandler(IApplicationDbContext context, IDateTimeProvider dateTimeProvider)
    {
        _context = context;
        _dateTimeProvider = dateTimeProvider;
    }

    public async Task<ParentStopChangeResponseDto> HandleAsync(
        ChangeStudentStopCommand command,
        CancellationToken cancellationToken = default)
    {
        var utcNow = _dateTimeProvider.UtcNow;

        var parent = await _context.Parents
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(p => p.UserId == command.ParentUserId && p.SchoolId == command.SchoolId, cancellationToken)
            ?? throw new UnauthorizedAccessException("Parent profile not found.");

        var student = await _context.Students
            .IgnoreQueryFilters()
            .Include(s => s.AssignedBus)
            .Include(s => s.ParentLinks)
            .FirstOrDefaultAsync(s => s.Id == command.StudentId && s.SchoolId == command.SchoolId && s.IsActive, cancellationToken)
            ?? throw new KeyNotFoundException("Student record not found.");

        var isLinked = student.ParentId == parent.Id || student.ParentLinks.Any(pl => pl.ParentId == parent.Id);
        if (!isLinked)
            throw new UnauthorizedAccessException("You are not authorized to update stops for this student.");

        if (!student.BusId.HasValue || student.AssignedBus == null)
            throw new InvalidOperationException("Student does not have an assigned bus yet.");

        var targetStop = await _context.RouteStops
            .IgnoreQueryFilters()
            .Include(rs => rs.Route)
            .FirstOrDefaultAsync(rs => rs.Id == command.TargetStopId && rs.SchoolId == command.SchoolId, cancellationToken)
            ?? throw new KeyNotFoundException("Selected bus stop was not found.");

        var targetBus = await BoardingSupportHelpers.FindCoveringBusForRouteAsync(
            _context, command.SchoolId, targetStop.RouteId, cancellationToken)
            ?? throw new InvalidOperationException("No active bus currently covers the selected stop.");

        var school = await _context.Schools
            .IgnoreQueryFilters()
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.Id == command.SchoolId, cancellationToken);

        var serviceDate = BoardingSupportHelpers.ResolveSchoolLocalDate(utcNow, school?.TimeZoneId);
        var normalizedShift = BoardingSupportHelpers.NormalizeShift(command.Shift);
        var displayShift = BoardingSupportHelpers.FormatDisplayShift(normalizedShift);

        var existingOverrides = await _context.StudentStopOverrides
            .IgnoreQueryFilters()
            .Where(o => o.SchoolId == command.SchoolId &&
                        o.StudentId == student.Id &&
                        o.ServiceDate == serviceDate &&
                        o.Shift == normalizedShift &&
                        o.IsActive)
            .ToListAsync(cancellationToken);

        foreach (var existing in existingOverrides)
        {
            existing.IsActive = false;
            existing.UpdatedAt = utcNow;
        }

        var trimmedReason = string.IsNullOrWhiteSpace(command.Reason)
            ? "Parent temporary stop change"
            : command.Reason.Trim();

        var newOverride = new StudentStopOverride
        {
            Id = Guid.CreateVersion7(),
            SchoolId = command.SchoolId,
            StudentId = student.Id,
            RequestedByParentId = parent.Id,
            Shift = normalizedShift,
            ServiceDate = serviceDate,
            OriginalBusId = student.BusId.Value,
            OriginalStopId = student.AssignedStopId,
            TargetBusId = targetBus.Id,
            TargetRouteId = targetStop.RouteId,
            TargetStopId = targetStop.Id,
            StopNameSnapshot = targetStop.StopName,
            StopSequenceSnapshot = targetStop.SequenceOrder,
            StopLatitudeSnapshot = targetStop.Latitude,
            StopLongitudeSnapshot = targetStop.Longitude,
            Reason = trimmedReason,
            IsActive = true
        };

        _context.StudentStopOverrides.Add(newOverride);

        var driverMap = await BoardingSupportHelpers.ResolveBusDriversMapAsync(_context, command.SchoolId, cancellationToken);
        var usualDriver = driverMap.TryGetValue(student.BusId.Value, out var ud)
            ? ud
            : new BoardingSupportHelpers.BusDriverContact(Guid.Empty, "Usual Driver", string.Empty);
        var targetDriver = driverMap.TryGetValue(targetBus.Id, out var td)
            ? td
            : new BoardingSupportHelpers.BusDriverContact(Guid.Empty, "Target Driver", string.Empty);

        var isCrossBus = targetBus.Id != student.BusId.Value;
        var summaryMsg = isCrossBus
            ? $"{student.FullName} temporarily reassigned for {displayShift}: {student.AssignedBus.BusNumber} -> {targetBus.BusNumber} at Stop #{targetStop.SequenceOrder} ({targetStop.StopName}, {targetStop.Latitude:F4}, {targetStop.Longitude:F4})."
            : $"{student.FullName}'s {displayShift} stop updated on {targetBus.BusNumber} to Stop #{targetStop.SequenceOrder} ({targetStop.StopName}, {targetStop.Latitude:F4}, {targetStop.Longitude:F4}).";

        _context.ParentNotifications.Add(new ParentNotification
        {
            Id = Guid.CreateVersion7(),
            SchoolId = command.SchoolId,
            ParentId = parent.Id,
            ParentUserId = parent.UserId,
            StudentId = student.Id,
            BusId = targetBus.Id,
            Title = isCrossBus ? "Temporary Bus & Stop Updated" : "Pickup/Drop Stop Updated",
            Message = summaryMsg,
            EventType = "STOP_OVERRIDE",
            BusNumber = targetBus.BusNumber,
            Latitude = targetStop.Latitude,
            Longitude = targetStop.Longitude,
            LocationLabel = $"Stop #{targetStop.SequenceOrder} • {targetStop.StopName}",
            DeliveryChannel = "SignalR+InApp",
            PushProviderStatus = "NotConfigured",
            IsRead = false,
            OccurredAt = utcNow
        });

        await _context.SaveChangesAsync(cancellationToken);

        return new ParentStopChangeResponseDto(
            Success: true,
            Message: summaryMsg,
            StudentName: student.FullName,
            UsualBusNumber: student.AssignedBus.BusNumber,
            UsualDriverName: usualDriver.DriverName,
            UsualDriverPhone: usualDriver.DriverPhone,
            TargetBusNumber: targetBus.BusNumber,
            TargetDriverName: targetDriver.DriverName,
            TargetDriverPhone: targetDriver.DriverPhone,
            StopName: targetStop.StopName,
            StopNumber: targetStop.SequenceOrder,
            Latitude: targetStop.Latitude,
            Longitude: targetStop.Longitude,
            Shift: displayShift,
            IsCrossBusTransfer: isCrossBus,
            UpdatedAtUtc: utcNow);
    }
}
