namespace SchoolTrack.Shared.DTOs.Routes;

public sealed record GeoPointDto(decimal Latitude, decimal Longitude);

public sealed record ParentPickupLocationDto(
    decimal? Latitude,
    decimal? Longitude,
    string? Label,
    DateTimeOffset? UpdatedAtUtc);

public sealed record UpdateParentPickupLocationRequest(
    decimal Latitude,
    decimal Longitude,
    string? Label = null);

public sealed record DriverLiveGpsRequest(
    decimal Latitude,
    decimal Longitude,
    decimal? SpeedKmh = null,
    decimal? Heading = null,
    decimal? AccuracyMeters = null);

public sealed record DriverLiveGpsResponseDto(
    bool Success,
    string BusNumber,
    decimal Latitude,
    decimal Longitude,
    DateTimeOffset RecordedAtUtc);

public sealed record ParentChildStopProgressDto(
    int SequenceOrder,
    string StopName,
    decimal Latitude,
    decimal Longitude,
    bool IsCompleted,
    bool IsCurrentNext,
    bool IsChildStop,
    double? DistanceFromBusKm = null);

public sealed record ParentChildLiveTripDto(
    Guid StudentId,
    string StudentName,
    string BusNumber,
    string RouteName,
    string DriverName,
    string DriverPhone,
    string Shift,
    string TripStatus,
    string BoardingStatus, // NOT_BOARDED, BOARDED, DROPPED_OFF
    decimal? BusLatitude,
    decimal? BusLongitude,
    decimal SpeedKmh,
    DateTimeOffset? BusLastUpdatedUtc,
    string ChildStopName,
    int ChildStopSequence,
    decimal ChildStopLatitude,
    decimal ChildStopLongitude,
    double? DistanceToChildStopKm,
    int? EstimatedMinutesAway,
    IReadOnlyList<ParentChildStopProgressDto> Stops,
    bool IsStopOverrideActive = false,
    string? OverrideNote = null);

public sealed record OptimizeFleetRoutesRequest(
    string Shift = "Morning",
    bool AllowCrossBusTransfer = true,
    bool EnforceStrictCapacity = true,
    string ObjectiveMode = "MinTimeBalanced",
    int MaxRouteDurationMinutes = 90,
    bool UseLiveParentPickupLocations = true);

public sealed record OptimizedStopVisitDto(
    Guid? StopId,
    string StopName,
    int SequenceOrder,
    decimal Latitude,
    decimal Longitude,
    double EtaMinutesFromStart,
    double CumulativeDistanceKm,
    int StudentCount,
    IReadOnlyList<string> StudentNames,
    string StopSource,
    bool IsCurrentStop = false,
    IReadOnlyList<Guid>? StudentIds = null);

public sealed record OptimizedBusRoutePlanDto(
    Guid BusId,
    string BusNumber,
    string RegistrationNumber,
    Guid RouteId,
    string RouteName,
    string DriverName,
    string DriverPhone,
    int Capacity,
    int AssignedStudentCount,
    double TotalDistanceKm,
    double TotalDurationMinutes,
    double WorkloadSharePercent,
    IReadOnlyList<GeoPointDto> PolylinePoints,
    IReadOnlyList<OptimizedStopVisitDto> Stops);

public sealed record StudentBusTransferDiffDto(
    Guid StudentId,
    string AdmissionNumber,
    string StudentName,
    string StopName,
    string FromBusNumber,
    string ToBusNumber,
    bool IsChanged);

public sealed record OptimizedFleetProposalDto(
    Guid ProposalId,
    string Status,
    string Shift,
    string ObjectiveMode,
    bool AllowCrossBusTransfer,
    bool EnforceStrictCapacity,
    string RoutingEngine,
    string SchoolName,
    decimal SchoolLatitude,
    decimal SchoolLongitude,
    double BaselineFleetDistanceKm,
    double BaselineFleetDurationMinutes,
    double OptimizedFleetDistanceKm,
    double OptimizedFleetDurationMinutes,
    double TimeSavedMinutes,
    double DistanceSavedKm,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset? ApprovedAtUtc,
    IReadOnlyList<OptimizedBusRoutePlanDto> BusPlans,
    IReadOnlyList<StudentBusTransferDiffDto> StudentTransfers);

public sealed record DriverRemainingRouteOptimizeRequest(
    decimal? CurrentLatitude = null,
    decimal? CurrentLongitude = null,
    string? Shift = null);

public sealed record DriverRemainingRouteDto(
    string BusNumber,
    string RouteName,
    string Shift,
    string RoutingEngine,
    decimal StartLatitude,
    decimal StartLongitude,
    decimal SchoolLatitude,
    decimal SchoolLongitude,
    double TotalRemainingDistanceKm,
    double TotalRemainingDurationMinutes,
    string GoogleMapsRoundTripUrl,
    IReadOnlyList<OptimizedStopVisitDto> Stops,
    IReadOnlyList<GeoPointDto> PolylinePoints);
