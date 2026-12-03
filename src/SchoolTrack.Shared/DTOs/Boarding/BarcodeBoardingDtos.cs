namespace SchoolTrack.Shared.DTOs.Boarding;

/// <summary>
/// Request payload transmitted by the authenticated driver scanner app.
/// Never accepts or trusts student IDs/names from client.
/// </summary>
public sealed record BarcodeScanRequest(
    string BarcodeToken,
    decimal? Latitude = null,
    decimal? Longitude = null,
    string? DeviceId = null,
    string? EventType = "BOARDING",
    DateTimeOffset? ClientCapturedAtUtc = null);

/// <summary>
/// Batch of offline pending barcode scans synchronized once connectivity returns.
/// </summary>
public sealed record OfflineBarcodeSyncRequest(
    IReadOnlyList<OfflineBarcodeScanItem> Scans);

public sealed record OfflineBarcodeScanItem(
    string LocalScanId,
    string BarcodeToken,
    decimal? Latitude,
    decimal? Longitude,
    string? DeviceId,
    string EventType,
    DateTimeOffset ClientCapturedAtUtc);

/// <summary>
/// Secure scanner response DTO. Deliberately omits all permanent internal UUIDs
/// (StudentId, ParentId, BusId, DriverId) so permanent database identifiers are never exposed.
/// </summary>
public sealed record BarcodeScanResponseDto(
    bool Success,
    string StatusCode,
    string Message,
    string? StudentName,
    string? StudentPhotoUrl,
    string? ClassSection,
    string? AdmissionNumber,
    string? ParentName,
    string? BusNumber,
    string? BoardingStatus,
    DateTimeOffset ScannedAtUtc,
    decimal? Latitude,
    decimal? Longitude,
    string? DeviceId,
    bool ParentNotified,
    string? NotificationSummary,
    string? LocalScanId = null,
    string? UsualBusNumber = null,
    string? UsualDriverName = null,
    string? UsualDriverPhone = null,
    bool IsStopOverrideActive = false,
    string? OverrideNote = null,
    string? OverrideTargetBusNumber = null,
    string? OverrideStopName = null,
    int? OverrideStopNumber = null,
    decimal? OverrideStopLatitude = null,
    decimal? OverrideStopLongitude = null,
    string? OverrideShift = null,
    string? OverrideReason = null);

/// <summary>
/// Driver roster summary and student attendance items for the driver's assigned bus ONLY.
/// </summary>
public sealed record DriverBusRosterDto(
    string BusNumber,
    string RegistrationNumber,
    string RouteName,
    string DriverName,
    string Shift,
    int TotalStudents,
    int BoardedCount,
    int NotBoardedCount,
    DateTimeOffset ServerTimeUtc,
    IReadOnlyList<DriverRosterStudentDto> Students);

public sealed record DriverRosterStudentDto(
    string AdmissionNumber,
    string? RollNumber,
    string FullName,
    string ClassSection,
    string? PhotoUrl,
    string ParentName,
    string ParentPhone,
    string? EmergencyContactPhone,
    string? SeatNumber,
    string? StopName,
    int StopSequence,
    string BoardingStatus, // BOARDED, NOT_BOARDED, DROPPED_OFF, TRANSFERRED
    DateTimeOffset? BoardedAtUtc,
    decimal? BoardingLatitude,
    decimal? BoardingLongitude,
    string? VerificationMethod,
    decimal? StopLatitude = null,
    decimal? StopLongitude = null,
    bool IsTemporaryTransferIn = false,
    bool IsTransferredOutToday = false,
    string? UsualBusNumber = null,
    string? UsualDriverName = null,
    string? UsualDriverPhone = null,
    string? TargetBusNumber = null,
    string? TargetDriverName = null,
    string? TargetDriverPhone = null,
    string? StopOverrideNote = null);

/// <summary>
/// Student ID Card payload containing dynamic linear barcode data (never permanent UUID).
/// </summary>
public sealed record StudentIdCardDto(
    Guid CardPreviewKey, // Ephemeral / non-UUID lookup or student ID for admin list key; barcode NEVER contains UUID
    string SchoolName,
    string SchoolCode,
    string StudentName,
    string AdmissionNumber,
    string? RollNumber,
    string ClassSection,
    string ParentName,
    string ParentPhone,
    string? EmergencyContactPhone,
    string BusNumber,
    string BusRegistrationNumber,
    string? PhotoUrl,
    string PublicBarcodeToken,
    string BarcodeFormat,
    DateTimeOffset? TokenIssuedAtUtc,
    DateTimeOffset? TokenExpiresAtUtc,
    bool IsActive);

/// <summary>
/// Persisted parent boarding notification payload.
/// </summary>
public sealed record ParentNotificationItemDto(
    Guid Id,
    string Title,
    string Message,
    string StudentName,
    string BusNumber,
    string EventType,
    decimal? Latitude,
    decimal? Longitude,
    string? LocationLabel,
    string DeliveryChannel,
    string PushProviderStatus,
    bool IsRead,
    DateTimeOffset OccurredAtUtc);

/// <summary>
/// Attendance / audit log entry for transport monitoring interfaces.
/// </summary>
public sealed record BoardingAttendanceAuditDto(
    string StudentName,
    string AdmissionNumber,
    string BusNumber,
    string DriverName,
    string EventType,
    string ScanStatus,
    string VerificationMethod,
    DateTimeOffset ScannedAtUtc,
    decimal? Latitude,
    decimal? Longitude,
    string? DeviceId);

public sealed record ReachedSchoolRequest(
    string? CurrentShift = null,
    decimal? Latitude = null,
    decimal? Longitude = null);

public sealed record ReachedSchoolResponseDto(
    bool Success,
    string CompletedShift,
    string ActiveShift,
    string Message,
    int ParentsNotifiedCount,
    DriverBusRosterDto FreshRoster);

public sealed record SchoolBusStopOptionDto(
    Guid BusId,
    string BusNumber,
    Guid RouteId,
    string RouteName,
    Guid StopId,
    string StopName,
    int StopNumber,
    decimal Latitude,
    decimal Longitude,
    int ScheduledOffsetMinutes,
    string DriverName,
    string DriverPhone);

public sealed record ParentStopChangeRequest(
    Guid TargetStopId,
    string Shift = "Morning",
    string? Reason = null);

public sealed record ParentStopChangeResponseDto(
    bool Success,
    string Message,
    string StudentName,
    string UsualBusNumber,
    string UsualDriverName,
    string UsualDriverPhone,
    string TargetBusNumber,
    string TargetDriverName,
    string TargetDriverPhone,
    string StopName,
    int StopNumber,
    decimal Latitude,
    decimal Longitude,
    string Shift,
    bool IsCrossBusTransfer,
    DateTimeOffset UpdatedAtUtc);
