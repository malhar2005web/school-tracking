using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using SchoolTrack.Application.Common.Interfaces;
using SchoolTrack.Domain.Constants;
using SchoolTrack.Domain.Entities;
using SchoolTrack.Domain.Interfaces;
using SchoolTrack.Shared.DTOs.Boarding;
using SchoolTrack.Shared.DTOs.RealTime;

namespace SchoolTrack.Application.Features.Boarding;

public sealed record ProcessBarcodeScanCommand(
    Guid DriverUserId,
    Guid SchoolId,
    string BarcodeToken,
    decimal? Latitude,
    decimal? Longitude,
    string? DeviceId,
    string? EventType,
    DateTimeOffset? ClientCapturedAtUtc,
    string? IpAddress,
    string? LocalScanId = null);

public sealed class ProcessBarcodeScanCommandHandler
{
    private readonly IApplicationDbContext _context;
    private readonly IBarcodeTokenService _barcodeTokenService;
    private readonly IDateTimeProvider _dateTimeProvider;
    private readonly ITrackingBroadcaster _broadcaster;
    private readonly ILogger<ProcessBarcodeScanCommandHandler> _logger;

    public ProcessBarcodeScanCommandHandler(
        IApplicationDbContext context,
        IBarcodeTokenService barcodeTokenService,
        IDateTimeProvider dateTimeProvider,
        ITrackingBroadcaster broadcaster,
        ILogger<ProcessBarcodeScanCommandHandler> logger)
    {
        _context = context;
        _barcodeTokenService = barcodeTokenService;
        _dateTimeProvider = dateTimeProvider;
        _broadcaster = broadcaster;
        _logger = logger;
    }

    public async Task<BarcodeScanResponseDto> HandleAsync(
        ProcessBarcodeScanCommand command,
        CancellationToken cancellationToken = default)
    {
        var utcNow = _dateTimeProvider.UtcNow;
        var eventType = NormalizeEventType(command.EventType);
        var tokenHint = _barcodeTokenService.GetRedactedHint(command.BarcodeToken);
        var tokenHash = string.IsNullOrWhiteSpace(command.BarcodeToken)
            ? "EMPTY"
            : _barcodeTokenService.HashToken(command.BarcodeToken);

        // 1. Verify authenticated driver and resolve assigned bus
        var driver = await _context.Drivers
            .IgnoreQueryFilters()
            .Include(d => d.User)
            .FirstOrDefaultAsync(d => d.UserId == command.DriverUserId && d.SchoolId == command.SchoolId, cancellationToken);

        if (driver == null)
        {
            await WriteAuditLogAsync(command.SchoolId, null, null, null, null, tokenHash, tokenHint, eventType,
                "UNAUTHORIZED_DRIVER", "Authenticated user does not have an active driver profile.",
                command.Latitude, command.Longitude, command.DeviceId, command.IpAddress, utcNow, cancellationToken);

            return Failure("UNAUTHORIZED_DRIVER", "Authenticated account is not registered as a bus driver.", utcNow, command);
        }

        var driverBus = await ResolveDriverBusAsync(command.SchoolId, driver.Id, cancellationToken);
        if (driverBus == null)
        {
            await WriteAuditLogAsync(command.SchoolId, null, null, driver.Id, null, tokenHash, tokenHint, eventType,
                "UNAUTHORIZED_DRIVER", "Driver does not have an active bus assignment.",
                command.Latitude, command.Longitude, command.DeviceId, command.IpAddress, utcNow, cancellationToken);

            return Failure("UNAUTHORIZED_DRIVER", "You do not have an active bus assigned. Contact dispatch.", utcNow, command);
        }

        // 2. Resolve active trip on driver's bus (auto-bind newest active or today's scheduled trip)
        var activeTrip = await _context.Trips
            .IgnoreQueryFilters()
            .Include(t => t.Route)
            .Where(t => t.SchoolId == command.SchoolId && t.BusId == driverBus.Id &&
                        (t.Status == TripStatuses.Started || t.Status == TripStatuses.InTransit))
            .OrderByDescending(t => t.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);

        if (activeTrip == null)
        {
            var today = DateOnly.FromDateTime(utcNow.UtcDateTime);
            activeTrip = await _context.Trips
                .IgnoreQueryFilters()
                .Include(t => t.Route)
                .Where(t => t.SchoolId == command.SchoolId && t.BusId == driverBus.Id && t.TripDate == today && t.Status == TripStatuses.Scheduled)
                .OrderByDescending(t => t.CreatedAt)
                .FirstOrDefaultAsync(cancellationToken);

            if (activeTrip != null)
            {
                activeTrip.TransitionTo(TripStatuses.InTransit, command.DriverUserId, "Auto-started upon driver barcode scan", utcNow);
            }
        }

        if (activeTrip == null)
        {
            await WriteAuditLogAsync(command.SchoolId, null, driverBus.Id, driver.Id, null, tokenHash, tokenHint, eventType,
                "NO_ACTIVE_TRIP", $"No active trip found for {driverBus.BusNumber}.",
                command.Latitude, command.Longitude, command.DeviceId, command.IpAddress, utcNow, cancellationToken);

            return Failure("NO_ACTIVE_TRIP", $"No active trip is scheduled or in transit for {driverBus.BusNumber}.", utcNow, command, driverBus.BusNumber);
        }

        // 3. Validate barcode token syntax (explicitly rejects raw UUIDs and malformed strings)
        if (!_barcodeTokenService.IsValidTokenFormat(command.BarcodeToken))
        {
            await WriteAuditLogAsync(command.SchoolId, null, driverBus.Id, driver.Id, activeTrip.Id, tokenHash, tokenHint, eventType,
                "INVALID_BARCODE", "Invalid barcode format or unsupported payload.",
                command.Latitude, command.Longitude, command.DeviceId, command.IpAddress, utcNow, cancellationToken);

            return Failure("INVALID_BARCODE", "Invalid barcode format. Please scan a valid SchoolTrack student ID card.", utcNow, command, driverBus.BusNumber);
        }

        // 4. Lookup student strictly by hashed barcode token
        var student = await _context.Students
            .IgnoreQueryFilters()
            .Include(s => s.Class)
            .Include(s => s.AssignedBus)
            .Include(s => s.PrimaryParent).ThenInclude(p => p!.User)
            .Include(s => s.ParentLinks).ThenInclude(pl => pl.Parent).ThenInclude(p => p!.User)
            .FirstOrDefaultAsync(s => s.BarcodeTokenHash == tokenHash, cancellationToken);

        if (student == null || student.SchoolId != command.SchoolId)
        {
            await WriteAuditLogAsync(command.SchoolId, null, driverBus.Id, driver.Id, activeTrip.Id, tokenHash, tokenHint, eventType,
                "UNKNOWN_TOKEN", "Barcode token does not match any enrolled student.",
                command.Latitude, command.Longitude, command.DeviceId, command.IpAddress, utcNow, cancellationToken);

            return Failure("UNKNOWN_TOKEN", "Unknown student barcode token. ID card not recognized.", utcNow, command, driverBus.BusNumber);
        }

        // 5. Check token revocation / expiration / student status
        if (student.IsBarcodeTokenRevoked ||
            (student.BarcodeTokenExpiresAt.HasValue && student.BarcodeTokenExpiresAt.Value < utcNow) ||
            !student.IsActive ||
            !string.Equals(student.Status, "Active", StringComparison.OrdinalIgnoreCase))
        {
            await WriteAuditLogAsync(command.SchoolId, student.Id, driverBus.Id, driver.Id, activeTrip.Id, tokenHash, tokenHint, eventType,
                "EXPIRED_OR_REVOKED", "Student barcode token is expired, revoked, or inactive.",
                command.Latitude, command.Longitude, command.DeviceId, command.IpAddress, utcNow, cancellationToken);

            return Failure("EXPIRED_OR_REVOKED", $"Barcode token for {student.FullName} is expired or revoked.", utcNow, command, driverBus.BusNumber);
        }

        var parentName = ResolvePrimaryParentName(student);
        var classSection = student.Class != null ? $"{student.Class.Grade} - {student.Class.Division}" : "Unassigned";

        // 6. Verify student is assigned to the authenticated driver's bus
        if (!student.BusId.HasValue || student.BusId.Value != driverBus.Id)
        {
            var assignedBusName = student.AssignedBus?.BusNumber ?? "another bus";
            var reason = $"{student.FullName} is assigned to {assignedBusName}, not {driverBus.BusNumber}.";

            await WriteAuditLogAsync(command.SchoolId, student.Id, driverBus.Id, driver.Id, activeTrip.Id, tokenHash, tokenHint, eventType,
                "WRONG_BUS", reason,
                command.Latitude, command.Longitude, command.DeviceId, command.IpAddress, utcNow, cancellationToken);

            return new BarcodeScanResponseDto(
                Success: false,
                StatusCode: "WRONG_BUS",
                Message: reason,
                StudentName: student.FullName,
                StudentPhotoUrl: student.PhotoUrl,
                ClassSection: classSection,
                AdmissionNumber: student.AdmissionNumber,
                ParentName: parentName,
                BusNumber: assignedBusName,
                BoardingStatus: "WRONG_BUS",
                ScannedAtUtc: utcNow,
                Latitude: command.Latitude,
                Longitude: command.Longitude,
                DeviceId: command.DeviceId,
                ParentNotified: false,
                NotificationSummary: null,
                LocalScanId: command.LocalScanId);
        }

        // 7. Prevent duplicate boarding events for the same trip
        var existingEvent = await _context.BoardingEvents
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(b => b.TripId == activeTrip.Id &&
                                      b.StudentId == student.Id &&
                                      b.EventType == eventType &&
                                      b.ScanStatus == BoardingScanTypes.StatusConfirmed,
                cancellationToken);

        if (existingEvent != null)
        {
            var dupMessage = $"{student.FullName} has already been marked {(eventType == BoardingScanTypes.EventBoarding ? "BOARDED" : "DROPPED OFF")} on {driverBus.BusNumber} for this trip.";

            await WriteAuditLogAsync(command.SchoolId, student.Id, driverBus.Id, driver.Id, activeTrip.Id, tokenHash, tokenHint, eventType,
                "DUPLICATE_BOARDING", dupMessage,
                command.Latitude, command.Longitude, command.DeviceId, command.IpAddress, utcNow, cancellationToken);

            return new BarcodeScanResponseDto(
                Success: false,
                StatusCode: "DUPLICATE_BOARDING",
                Message: dupMessage,
                StudentName: student.FullName,
                StudentPhotoUrl: student.PhotoUrl,
                ClassSection: classSection,
                AdmissionNumber: student.AdmissionNumber,
                ParentName: parentName,
                BusNumber: driverBus.BusNumber,
                BoardingStatus: eventType == BoardingScanTypes.EventBoarding ? "BOARDED" : "DROPPED_OFF",
                ScannedAtUtc: existingEvent.ScannedAt,
                Latitude: existingEvent.Latitude,
                Longitude: existingEvent.Longitude,
                DeviceId: existingEvent.DeviceId,
                ParentNotified: false,
                NotificationSummary: null,
                LocalScanId: command.LocalScanId);
        }

        // 8. Record BoardingEvent with authoritative Server Timestamp + GPS + Driver + Bus
        var scanType = eventType == BoardingScanTypes.EventDropping
            ? BoardingScanTypes.DropOff
            : BoardingScanTypes.Boarding;

        var boardingEvent = new BoardingEvent
        {
            Id = Guid.CreateVersion7(),
            SchoolId = command.SchoolId,
            TripId = activeTrip.Id,
            StudentId = student.Id,
            RfidCardId = null,
            RfidDeviceId = null,
            RouteStopId = student.AssignedStopId,
            BusId = driverBus.Id,
            DriverId = driver.Id,
            ScanType = scanType,
            EventType = eventType,
            Latitude = command.Latitude,
            Longitude = command.Longitude,
            DeviceId = string.IsNullOrWhiteSpace(command.DeviceId) ? "MOBILE-DRIVER-SCANNER" : command.DeviceId.Trim(),
            ScanStatus = BoardingScanTypes.StatusConfirmed,
            VerificationMethod = BoardingScanTypes.MethodBarcode,
            ScannedAt = utcNow,
            RecordedAt = utcNow,
            IsManualOverride = false,
            Notes = command.ClientCapturedAtUtc.HasValue
                ? $"Offline sync capture UTC: {command.ClientCapturedAtUtc:O}"
                : "Barcode ID scan verified"
        };

        _context.BoardingEvents.Add(boardingEvent);

        _context.ScanAuditLogs.Add(new ScanAuditLog
        {
            Id = Guid.CreateVersion7(),
            SchoolId = command.SchoolId,
            StudentId = student.Id,
            BusId = driverBus.Id,
            DriverId = driver.Id,
            TripId = activeTrip.Id,
            TokenHash = tokenHash,
            TokenHint = tokenHint,
            EventType = eventType,
            ScanStatus = BoardingScanTypes.StatusConfirmed,
            FailureReason = null,
            Latitude = command.Latitude,
            Longitude = command.Longitude,
            DeviceId = boardingEvent.DeviceId,
            IpAddress = command.IpAddress,
            AttemptedAt = utcNow
        });

        // 9. Create & dispatch Parent Notifications for all linked parents
        var school = await _context.Schools.IgnoreQueryFilters()
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.Id == command.SchoolId, cancellationToken);
        var localTimeFormatted = FormatLocalTime(utcNow, school?.TimeZoneId);
        var locationLabel = command.Latitude.HasValue && command.Longitude.HasValue
            ? $"GPS ({command.Latitude.Value:F4}, {command.Longitude.Value:F4})"
            : null;
        var actionVerb = eventType == BoardingScanTypes.EventDropping ? "dropped off from" : "boarded";
        var notifMessage = locationLabel != null
            ? $"Your child {student.FullName} has {actionVerb} {driverBus.BusNumber} at {localTimeFormatted} ({locationLabel})."
            : $"Your child {student.FullName} has {actionVerb} {driverBus.BusNumber} at {localTimeFormatted}.";

        var linkedParents = CollectLinkedParents(student);
        var parentUserIds = new List<Guid>();

        foreach (var parent in linkedParents)
        {
            parentUserIds.Add(parent.UserId);
            _context.ParentNotifications.Add(new ParentNotification
            {
                Id = Guid.CreateVersion7(),
                SchoolId = command.SchoolId,
                ParentId = parent.Id,
                ParentUserId = parent.UserId,
                StudentId = student.Id,
                BusId = driverBus.Id,
                BoardingEventId = boardingEvent.Id,
                Title = eventType == BoardingScanTypes.EventDropping ? "Child Dropped Off" : "Child Boarded Bus",
                Message = notifMessage,
                EventType = eventType,
                BusNumber = driverBus.BusNumber,
                Latitude = command.Latitude,
                Longitude = command.Longitude,
                LocationLabel = locationLabel,
                DeliveryChannel = "SignalR+InApp",
                PushProviderStatus = "NotConfigured",
                IsRead = false,
                OccurredAt = utcNow
            });
        }

        await _context.SaveChangesAsync(cancellationToken);

        // Broadcast via SignalR notification hub
        var rtNotification = new BoardingNotificationDto(
            boardingEvent.Id,
            command.SchoolId,
            activeTrip.Id,
            activeTrip.Route?.Name ?? "Assigned Route",
            driverBus.Id,
            driverBus.BusNumber,
            student.Id,
            student.FullName,
            student.AdmissionNumber,
            classSection,
            scanType,
            student.AssignedStopId,
            locationLabel,
            command.Latitude,
            command.Longitude,
            utcNow,
            notifMessage);

        if (parentUserIds.Count > 0)
        {
            try
            {
                await _broadcaster.BroadcastBoardingNotificationAsync(rtNotification, parentUserIds, cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "SignalR broadcast encountered an error for student {AdmissionNumber}; persisted notification remains available.", student.AdmissionNumber);
            }
        }

        return new BarcodeScanResponseDto(
            Success: true,
            StatusCode: "BOARDED",
            Message: $"{student.FullName} verified onboard {driverBus.BusNumber}.",
            StudentName: student.FullName,
            StudentPhotoUrl: student.PhotoUrl,
            ClassSection: classSection,
            AdmissionNumber: student.AdmissionNumber,
            ParentName: parentName,
            BusNumber: driverBus.BusNumber,
            BoardingStatus: eventType == BoardingScanTypes.EventDropping ? "DROPPED_OFF" : "BOARDED",
            ScannedAtUtc: utcNow,
            Latitude: command.Latitude,
            Longitude: command.Longitude,
            DeviceId: boardingEvent.DeviceId,
            ParentNotified: parentUserIds.Count > 0,
            NotificationSummary: parentUserIds.Count > 0 ? notifMessage : "No parent linked",
            LocalScanId: command.LocalScanId);
    }

    private async Task<Bus?> ResolveDriverBusAsync(Guid schoolId, Guid driverId, CancellationToken cancellationToken)
    {
        var assignment = await _context.BusAssignments
            .IgnoreQueryFilters()
            .Include(ba => ba.Bus)
            .FirstOrDefaultAsync(ba => ba.SchoolId == schoolId && ba.DriverId == driverId && ba.IsCurrent, cancellationToken);

        if (assignment?.Bus != null)
            return assignment.Bus;

        return await _context.Buses
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(b => b.SchoolId == schoolId && b.DriverId == driverId && b.IsActive, cancellationToken);
    }

    private async Task WriteAuditLogAsync(
        Guid schoolId,
        Guid? studentId,
        Guid? busId,
        Guid? driverId,
        Guid? tripId,
        string tokenHash,
        string tokenHint,
        string eventType,
        string status,
        string reason,
        decimal? lat,
        decimal? lng,
        string? deviceId,
        string? ipAddress,
        DateTimeOffset attemptedAt,
        CancellationToken cancellationToken)
    {
        _context.ScanAuditLogs.Add(new ScanAuditLog
        {
            Id = Guid.CreateVersion7(),
            SchoolId = schoolId,
            StudentId = studentId,
            BusId = busId,
            DriverId = driverId,
            TripId = tripId,
            TokenHash = tokenHash,
            TokenHint = tokenHint,
            EventType = eventType,
            ScanStatus = status,
            FailureReason = reason,
            Latitude = lat,
            Longitude = lng,
            DeviceId = deviceId,
            IpAddress = ipAddress,
            AttemptedAt = attemptedAt
        });
        await _context.SaveChangesAsync(cancellationToken);
    }

    private static BarcodeScanResponseDto Failure(
        string code,
        string message,
        DateTimeOffset utcNow,
        ProcessBarcodeScanCommand cmd,
        string? busNumber = null) =>
        new(
            Success: false,
            StatusCode: code,
            Message: message,
            StudentName: null,
            StudentPhotoUrl: null,
            ClassSection: null,
            AdmissionNumber: null,
            ParentName: null,
            BusNumber: busNumber,
            BoardingStatus: null,
            ScannedAtUtc: utcNow,
            Latitude: cmd.Latitude,
            Longitude: cmd.Longitude,
            DeviceId: cmd.DeviceId,
            ParentNotified: false,
            NotificationSummary: null,
            LocalScanId: cmd.LocalScanId);

    private static string NormalizeEventType(string? raw)
    {
        if (string.Equals(raw?.Trim(), BoardingScanTypes.EventDropping, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(raw?.Trim(), BoardingScanTypes.DropOff, StringComparison.OrdinalIgnoreCase))
        {
            return BoardingScanTypes.EventDropping;
        }
        return BoardingScanTypes.EventBoarding;
    }

    private static string ResolvePrimaryParentName(Student student)
    {
        if (student.PrimaryParent != null)
            return !string.IsNullOrWhiteSpace(student.PrimaryParent.FullName)
                ? student.PrimaryParent.FullName
                : (student.PrimaryParent.User?.FullName ?? "Guardian");

        var firstLink = student.ParentLinks.FirstOrDefault()?.Parent;
        if (firstLink != null)
            return !string.IsNullOrWhiteSpace(firstLink.FullName)
                ? firstLink.FullName
                : (firstLink.User?.FullName ?? "Guardian");

        return "Guardian";
    }

    private static List<Parent> CollectLinkedParents(Student student)
    {
        var map = new Dictionary<Guid, Parent>();
        if (student.PrimaryParent != null)
        {
            map[student.PrimaryParent.Id] = student.PrimaryParent;
        }
        foreach (var link in student.ParentLinks)
        {
            if (link.Parent != null)
            {
                map[link.Parent.Id] = link.Parent;
            }
        }
        return map.Values.ToList();
    }

    private static string FormatLocalTime(DateTimeOffset utcTime, string? timeZoneId)
    {
        if (!string.IsNullOrWhiteSpace(timeZoneId))
        {
            try
            {
                var tz = TimeZoneInfo.FindSystemTimeZoneById(timeZoneId);
                return TimeZoneInfo.ConvertTime(utcTime, tz).ToString("hh:mm tt", CultureInfo.InvariantCulture);
            }
            catch
            {
                // Fall back to IST / UTC
            }
        }

        try
        {
            var ist = TimeZoneInfo.FindSystemTimeZoneById("Asia/Kolkata");
            return TimeZoneInfo.ConvertTime(utcTime, ist).ToString("hh:mm tt", CultureInfo.InvariantCulture);
        }
        catch
        {
            return utcTime.ToString("hh:mm tt 'UTC'", CultureInfo.InvariantCulture);
        }
    }
}

public sealed record SyncOfflineBarcodeScansCommand(
    Guid DriverUserId,
    Guid SchoolId,
    IReadOnlyList<OfflineBarcodeScanItem> Scans,
    string? IpAddress);

public sealed class SyncOfflineBarcodeScansCommandHandler
{
    private readonly ProcessBarcodeScanCommandHandler _scanHandler;

    public SyncOfflineBarcodeScansCommandHandler(ProcessBarcodeScanCommandHandler scanHandler)
    {
        _scanHandler = scanHandler;
    }

    public async Task<IReadOnlyList<BarcodeScanResponseDto>> HandleAsync(
        SyncOfflineBarcodeScansCommand command,
        CancellationToken cancellationToken = default)
    {
        var results = new List<BarcodeScanResponseDto>();
        foreach (var item in command.Scans.OrderBy(s => s.ClientCapturedAtUtc))
        {
            var res = await _scanHandler.HandleAsync(new ProcessBarcodeScanCommand(
                command.DriverUserId,
                command.SchoolId,
                item.BarcodeToken,
                item.Latitude,
                item.Longitude,
                item.DeviceId,
                item.EventType,
                item.ClientCapturedAtUtc,
                command.IpAddress,
                item.LocalScanId), cancellationToken);
            results.Add(res);
        }
        return results;
    }
}

public sealed record GetDriverBusRosterQuery(Guid DriverUserId, Guid SchoolId);

public sealed class GetDriverBusRosterQueryHandler
{
    private readonly IApplicationDbContext _context;
    private readonly IDateTimeProvider _dateTimeProvider;

    public GetDriverBusRosterQueryHandler(IApplicationDbContext context, IDateTimeProvider dateTimeProvider)
    {
        _context = context;
        _dateTimeProvider = dateTimeProvider;
    }

    public async Task<DriverBusRosterDto> HandleAsync(GetDriverBusRosterQuery query, CancellationToken cancellationToken = default)
    {
        var utcNow = _dateTimeProvider.UtcNow;

        var driver = await _context.Drivers
            .IgnoreQueryFilters()
            .Include(d => d.User)
            .FirstOrDefaultAsync(d => d.UserId == query.DriverUserId && d.SchoolId == query.SchoolId, cancellationToken)
            ?? throw new UnauthorizedAccessException("Driver profile not found.");

        var assignment = await _context.BusAssignments
            .IgnoreQueryFilters()
            .Include(ba => ba.Bus).ThenInclude(b => b!.PrimaryRoute)
            .FirstOrDefaultAsync(ba => ba.SchoolId == query.SchoolId && ba.DriverId == driver.Id && ba.IsCurrent, cancellationToken);

        var bus = assignment?.Bus ?? await _context.Buses
            .IgnoreQueryFilters()
            .Include(b => b.PrimaryRoute)
            .FirstOrDefaultAsync(b => b.SchoolId == query.SchoolId && b.DriverId == driver.Id && b.IsActive, cancellationToken)
            ?? throw new KeyNotFoundException("No bus is assigned to this driver.");

        var activeTrip = await _context.Trips
            .IgnoreQueryFilters()
            .Include(t => t.Route)
            .Where(t => t.SchoolId == query.SchoolId && t.BusId == bus.Id &&
                        (t.Status == TripStatuses.Started || t.Status == TripStatuses.InTransit))
            .OrderByDescending(t => t.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);

        // Strictly return ONLY students assigned to this authenticated driver's bus
        var students = await _context.Students
            .IgnoreQueryFilters()
            .Include(s => s.Class)
            .Include(s => s.PrimaryParent).ThenInclude(p => p!.User)
            .Include(s => s.ParentLinks).ThenInclude(pl => pl.Parent)
            .Where(s => s.SchoolId == query.SchoolId && s.BusId == bus.Id && s.IsActive)
            .OrderBy(s => s.RollNumber).ThenBy(s => s.FirstName)
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        var stopLookup = await _context.RouteStops
            .IgnoreQueryFilters()
            .Where(rs => rs.SchoolId == query.SchoolId)
            .AsNoTracking()
            .ToDictionaryAsync(rs => rs.Id, cancellationToken);

        var confirmedEvents = activeTrip != null
            ? await _context.BoardingEvents
                .IgnoreQueryFilters()
                .Where(b => b.TripId == activeTrip.Id && b.ScanStatus == BoardingScanTypes.StatusConfirmed)
                .OrderByDescending(b => b.ScannedAt)
                .AsNoTracking()
                .ToListAsync(cancellationToken)
            : new List<BoardingEvent>();

        var rosterStudents = new List<DriverRosterStudentDto>(students.Count);
        int boardedCount = 0;

        foreach (var s in students)
        {
            var latestForStudent = confirmedEvents.FirstOrDefault(e => e.StudentId == s.Id);
            string boardingStatus = "NOT_BOARDED";
            if (latestForStudent != null)
            {
                if (latestForStudent.EventType == BoardingScanTypes.EventDropping || latestForStudent.ScanType == BoardingScanTypes.DropOff)
                {
                    boardingStatus = "DROPPED_OFF";
                }
                else
                {
                    boardingStatus = "BOARDED";
                    boardedCount++;
                }
            }

            var parent = s.PrimaryParent ?? s.ParentLinks.FirstOrDefault()?.Parent;
            var stop = s.AssignedStopId.HasValue && stopLookup.TryGetValue(s.AssignedStopId.Value, out var foundStop)
                ? foundStop
                : null;

            rosterStudents.Add(new DriverRosterStudentDto(
                AdmissionNumber: s.AdmissionNumber,
                RollNumber: s.RollNumber,
                FullName: s.FullName,
                ClassSection: s.Class != null ? $"{s.Class.Grade} - {s.Class.Division}" : "Unassigned",
                PhotoUrl: s.PhotoUrl,
                ParentName: parent != null && !string.IsNullOrWhiteSpace(parent.FullName) ? parent.FullName : (parent?.User?.FullName ?? "Guardian"),
                ParentPhone: parent?.PrimaryPhone ?? s.EmergencyContactPhone ?? string.Empty,
                EmergencyContactPhone: s.EmergencyContactPhone,
                SeatNumber: s.SeatNumber,
                StopName: stop?.StopName ?? "Assigned Bus Stop",
                StopSequence: stop?.SequenceOrder ?? 1,
                BoardingStatus: boardingStatus,
                BoardedAtUtc: latestForStudent?.ScannedAt,
                BoardingLatitude: latestForStudent?.Latitude,
                BoardingLongitude: latestForStudent?.Longitude,
                VerificationMethod: latestForStudent?.VerificationMethod));
        }

        return new DriverBusRosterDto(
            BusNumber: bus.BusNumber,
            RegistrationNumber: bus.RegistrationNumber,
            RouteName: activeTrip?.Route?.Name ?? bus.PrimaryRoute?.Name ?? "Assigned Route",
            DriverName: driver.User?.FullName ?? "Driver",
            Shift: activeTrip?.Shift ?? TripShifts.Morning,
            TotalStudents: rosterStudents.Count,
            BoardedCount: boardedCount,
            NotBoardedCount: rosterStudents.Count - boardedCount,
            ServerTimeUtc: utcNow,
            Students: rosterStudents);
    }
}

public sealed record GetBoardingAuditLogsQuery(Guid SchoolId, int Take = 50);

public sealed class GetBoardingAuditLogsQueryHandler
{
    private readonly IApplicationDbContext _context;

    public GetBoardingAuditLogsQueryHandler(IApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<IReadOnlyList<BoardingAttendanceAuditDto>> HandleAsync(
        GetBoardingAuditLogsQuery query,
        CancellationToken cancellationToken = default)
    {
        var events = await _context.BoardingEvents
            .IgnoreQueryFilters()
            .Include(b => b.Student)
            .Include(b => b.Bus)
            .Include(b => b.Driver).ThenInclude(d => d!.User)
            .Where(b => b.SchoolId == query.SchoolId)
            .OrderByDescending(b => b.ScannedAt)
            .Take(Math.Clamp(query.Take, 1, 200))
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        return events.Select(b => new BoardingAttendanceAuditDto(
            StudentName: b.Student?.FullName ?? "Unknown",
            AdmissionNumber: b.Student?.AdmissionNumber ?? "-",
            BusNumber: b.Bus?.BusNumber ?? "-",
            DriverName: b.Driver?.User?.FullName ?? "RFID Gate",
            EventType: b.EventType,
            ScanStatus: b.ScanStatus,
            VerificationMethod: b.VerificationMethod,
            ScannedAtUtc: b.ScannedAt,
            Latitude: b.Latitude,
            Longitude: b.Longitude,
            DeviceId: b.DeviceId)).ToList();
    }
}

public sealed record CompleteShiftAndStartNextTripCommand(
    Guid DriverUserId,
    Guid SchoolId,
    string? CurrentShift = null,
    decimal? Latitude = null,
    decimal? Longitude = null);

public sealed class CompleteShiftAndStartNextTripCommandHandler
{
    private readonly IApplicationDbContext _context;
    private readonly IDateTimeProvider _dateTimeProvider;
    private readonly ITrackingBroadcaster _broadcaster;
    private readonly GetDriverBusRosterQueryHandler _rosterHandler;

    public CompleteShiftAndStartNextTripCommandHandler(
        IApplicationDbContext context,
        IDateTimeProvider dateTimeProvider,
        ITrackingBroadcaster broadcaster,
        GetDriverBusRosterQueryHandler rosterHandler)
    {
        _context = context;
        _dateTimeProvider = dateTimeProvider;
        _broadcaster = broadcaster;
        _rosterHandler = rosterHandler;
    }

    public async Task<ReachedSchoolResponseDto> HandleAsync(
        CompleteShiftAndStartNextTripCommand command,
        CancellationToken cancellationToken = default)
    {
        var utcNow = _dateTimeProvider.UtcNow;

        var driver = await _context.Drivers
            .IgnoreQueryFilters()
            .Include(d => d.User)
            .FirstOrDefaultAsync(d => d.UserId == command.DriverUserId && d.SchoolId == command.SchoolId, cancellationToken)
            ?? throw new UnauthorizedAccessException("Driver profile not found.");

        var assignment = await _context.BusAssignments
            .IgnoreQueryFilters()
            .Include(ba => ba.Bus)
            .FirstOrDefaultAsync(ba => ba.SchoolId == command.SchoolId && ba.DriverId == driver.Id && ba.IsCurrent, cancellationToken);

        var bus = assignment?.Bus ?? await _context.Buses
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(b => b.SchoolId == command.SchoolId && b.DriverId == driver.Id && b.IsActive, cancellationToken)
            ?? throw new KeyNotFoundException("No bus is assigned to this driver.");

        var activeTrips = await _context.Trips
            .IgnoreQueryFilters()
            .Where(t => t.SchoolId == command.SchoolId && t.BusId == bus.Id &&
                        (t.Status == TripStatuses.Started || t.Status == TripStatuses.InTransit || t.Status == TripStatuses.Arrived))
            .OrderByDescending(t => t.CreatedAt)
            .ToListAsync(cancellationToken);

        string completedShift = TripShifts.Morning;
        int notifiedCount = 0;

        if (activeTrips.Count > 0)
        {
            var latestActive = activeTrips[0];
            completedShift = latestActive.Shift;

            // Collect students who boarded the completed trip so their parents get arrival confirmation
            var boardedStudentIds = await _context.BoardingEvents
                .IgnoreQueryFilters()
                .Where(b => b.TripId == latestActive.Id && b.ScanStatus == BoardingScanTypes.StatusConfirmed)
                .Select(b => b.StudentId)
                .Distinct()
                .ToListAsync(cancellationToken);

            foreach (var trip in activeTrips)
            {
                if (trip.Status == TripStatuses.Started)
                    trip.TransitionTo(TripStatuses.InTransit, command.DriverUserId, "Transitioned for shift completion", utcNow);
                if (trip.Status == TripStatuses.InTransit)
                    trip.TransitionTo(TripStatuses.Arrived, command.DriverUserId, "Bus arrived at destination", utcNow);
                if (trip.Status == TripStatuses.Arrived)
                    trip.TransitionTo(TripStatuses.Completed, command.DriverUserId, "Reached school / shift completed by driver", utcNow);
            }

            if (boardedStudentIds.Count > 0)
            {
                var school = await _context.Schools.IgnoreQueryFilters().AsNoTracking()
                    .FirstOrDefaultAsync(s => s.Id == command.SchoolId, cancellationToken);

                var students = await _context.Students
                    .IgnoreQueryFilters()
                    .Include(s => s.PrimaryParent)
                    .Include(s => s.ParentLinks).ThenInclude(pl => pl.Parent)
                    .Where(s => boardedStudentIds.Contains(s.Id))
                    .ToListAsync(cancellationToken);

                var isMorningCompleted = completedShift == TripShifts.Morning;
                var title = isMorningCompleted ? "Bus Reached School" : "Evening Drop-off Complete";

                foreach (var student in students)
                {
                    var parentMap = new Dictionary<Guid, Parent>();
                    if (student.PrimaryParent != null) parentMap[student.PrimaryParent.Id] = student.PrimaryParent;
                    foreach (var pl in student.ParentLinks)
                    {
                        if (pl.Parent != null) parentMap[pl.Parent.Id] = pl.Parent;
                    }

                    foreach (var parent in parentMap.Values)
                    {
                        notifiedCount++;
                        _context.ParentNotifications.Add(new ParentNotification
                        {
                            Id = Guid.CreateVersion7(),
                            SchoolId = command.SchoolId,
                            ParentId = parent.Id,
                            ParentUserId = parent.UserId,
                            StudentId = student.Id,
                            BusId = bus.Id,
                            Title = title,
                            Message = isMorningCompleted
                                ? $"{bus.BusNumber} has safely reached {school?.Name ?? "school"} with {student.FullName}."
                                : $"{bus.BusNumber} completed the evening drop-off trip for {student.FullName}.",
                            EventType = BoardingScanTypes.EventDropping,
                            BusNumber = bus.BusNumber,
                            Latitude = command.Latitude,
                            Longitude = command.Longitude,
                            LocationLabel = isMorningCompleted ? "School Gate Arrival" : "Route Complete",
                            DeliveryChannel = "SignalR+InApp",
                            PushProviderStatus = "NotConfigured",
                            IsRead = false,
                            OccurredAt = utcNow
                        });
                    }
                }
            }
        }
        else if (!string.IsNullOrWhiteSpace(command.CurrentShift))
        {
            completedShift = command.CurrentShift.Equals("Evening", StringComparison.OrdinalIgnoreCase) ||
                             command.CurrentShift.Equals("Afternoon", StringComparison.OrdinalIgnoreCase)
                ? TripShifts.Afternoon
                : TripShifts.Morning;
        }

        var nextShift = completedShift == TripShifts.Morning ? TripShifts.Afternoon : TripShifts.Morning;

        // Resolve route matching nextShift (or bus's assigned route / active trip route)
        var preferredDirection = nextShift == TripShifts.Afternoon
            ? RouteDirectionTypes.AfternoonDrop
            : RouteDirectionTypes.MorningPickup;

        var routeId = activeTrips.FirstOrDefault()?.RouteId
            ?? bus.RouteId
            ?? await _context.Routes.IgnoreQueryFilters()
                .Where(r => r.SchoolId == command.SchoolId && r.DirectionType == preferredDirection && r.IsActive)
                .Select(r => (Guid?)r.Id)
                .FirstOrDefaultAsync(cancellationToken)
            ?? await _context.Routes.IgnoreQueryFilters()
                .Where(r => r.SchoolId == command.SchoolId && r.IsActive)
                .Select(r => (Guid?)r.Id)
                .FirstOrDefaultAsync(cancellationToken)
            ?? throw new InvalidOperationException("No active route found for school.");

        var nextTrip = new Trip
        {
            Id = Guid.CreateVersion7(),
            SchoolId = command.SchoolId,
            RouteId = routeId,
            BusId = bus.Id,
            DriverId = driver.Id,
            TripDate = DateOnly.FromDateTime(utcNow.UtcDateTime),
            Shift = nextShift,
            Status = TripStatuses.Scheduled,
            ScheduledStartAt = utcNow,
            CreatedAt = utcNow.AddSeconds(1)
        };
        nextTrip.TransitionTo(TripStatuses.Started, command.DriverUserId, $"Auto-opened for {nextShift} boarding after Reached School", utcNow);
        nextTrip.TransitionTo(TripStatuses.InTransit, command.DriverUserId, $"Ready for {nextShift} student barcode scans", utcNow);

        _context.Trips.Add(nextTrip);
        await _context.SaveChangesAsync(cancellationToken);

        await _broadcaster.BroadcastTripStatusChangedAsync(new TripStatusChangedDto(
            TripId: nextTrip.Id,
            SchoolId: command.SchoolId,
            RouteId: routeId,
            RouteName: bus.PrimaryRoute?.Name ?? "Assigned Route",
            BusId: bus.Id,
            BusNumber: bus.BusNumber,
            DriverId: driver.Id,
            DriverName: driver.User?.FullName ?? "Driver",
            PreviousStatus: TripStatuses.Completed,
            NewStatus: TripStatuses.InTransit,
            Timestamp: utcNow,
            Notes: $"Shift switched to {nextShift}"), cancellationToken);

        var freshRoster = await _rosterHandler.HandleAsync(
            new GetDriverBusRosterQuery(command.DriverUserId, command.SchoolId),
            cancellationToken);

        var displayNextShift = nextShift == TripShifts.Afternoon ? "Evening" : "Morning";
        var msg = completedShift == TripShifts.Morning
            ? $"Reached School! Morning trip closed. Evening boarding scanner is ready (0/{freshRoster.TotalStudents})."
            : $"Evening trip completed! Scanner reset to 0/{freshRoster.TotalStudents} for Morning.";

        return new ReachedSchoolResponseDto(
            Success: true,
            CompletedShift: completedShift == TripShifts.Afternoon ? "Evening" : "Morning",
            ActiveShift: displayNextShift,
            Message: msg,
            ParentsNotifiedCount: notifiedCount,
            FreshRoster: freshRoster);
    }
}
