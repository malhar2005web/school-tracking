using SchoolTrack.Domain.Common;

namespace SchoolTrack.Domain.Entities;

/// <summary>
/// Immutable security audit record capturing every barcode/boarding scan attempt (successful or rejected).
/// </summary>
public sealed class ScanAuditLog : TenantEntity
{
    public Guid? StudentId { get; set; }
    public Guid? BusId { get; set; }
    public Guid? DriverId { get; set; }
    public Guid? TripId { get; set; }
    public string TokenHash { get; set; } = string.Empty;
    public string TokenHint { get; set; } = string.Empty;
    public string EventType { get; set; } = "BOARDING";
    public string ScanStatus { get; set; } = string.Empty; // CONFIRMED, INVALID_BARCODE, UNKNOWN_TOKEN, WRONG_BUS, DUPLICATE_BOARDING, EXPIRED_OR_REVOKED, NO_ACTIVE_TRIP, UNAUTHORIZED
    public string? FailureReason { get; set; }
    public decimal? Latitude { get; set; }
    public decimal? Longitude { get; set; }
    public string? DeviceId { get; set; }
    public string? IpAddress { get; set; }
    public DateTimeOffset AttemptedAt { get; set; }

    public Student? Student { get; set; }
    public Bus? Bus { get; set; }
    public Driver? Driver { get; set; }
    public Trip? Trip { get; set; }
}
