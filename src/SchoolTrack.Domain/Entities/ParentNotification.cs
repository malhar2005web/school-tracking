using SchoolTrack.Domain.Common;

namespace SchoolTrack.Domain.Entities;

/// <summary>
/// Persisted parent safety notification generated when a child boards or deboards a bus.
/// </summary>
public sealed class ParentNotification : TenantEntity
{
    public Guid ParentId { get; set; }
    public Guid ParentUserId { get; set; }
    public Guid StudentId { get; set; }
    public Guid BusId { get; set; }
    public Guid? BoardingEventId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public string EventType { get; set; } = "BOARDING";
    public string BusNumber { get; set; } = string.Empty;
    public decimal? Latitude { get; set; }
    public decimal? Longitude { get; set; }
    public string? LocationLabel { get; set; }
    public string DeliveryChannel { get; set; } = "SignalR+InApp";
    public string PushProviderStatus { get; set; } = "NotConfigured";
    public bool IsRead { get; set; }
    public DateTimeOffset? ReadAt { get; set; }
    public DateTimeOffset OccurredAt { get; set; }

    public Parent? Parent { get; set; }
    public User? ParentUser { get; set; }
    public Student? Student { get; set; }
    public Bus? Bus { get; set; }
    public BoardingEvent? BoardingEvent { get; set; }
}
