using SchoolTrack.Domain.Common;

namespace SchoolTrack.Domain.Entities;

/// <summary>
/// Parent-requested temporary pickup/drop stop override for a single student on a specific service date and shift,
/// optionally redirecting the child onto another school bus that covers the selected stop.
/// </summary>
public sealed class StudentStopOverride : TenantEntity
{
    public Guid StudentId { get; set; }
    public Guid RequestedByParentId { get; set; }
    public string Shift { get; set; } = "Morning";
    public DateOnly ServiceDate { get; set; }

    public Guid OriginalBusId { get; set; }
    public Guid? OriginalStopId { get; set; }

    public Guid TargetBusId { get; set; }
    public Guid TargetRouteId { get; set; }
    public Guid TargetStopId { get; set; }

    public string StopNameSnapshot { get; set; } = string.Empty;
    public int StopSequenceSnapshot { get; set; }
    public decimal StopLatitudeSnapshot { get; set; }
    public decimal StopLongitudeSnapshot { get; set; }

    public string? Reason { get; set; }
    public bool IsActive { get; set; } = true;

    public Student? Student { get; set; }
    public Parent? RequestedByParent { get; set; }
    public Bus? OriginalBus { get; set; }
    public Bus? TargetBus { get; set; }
    public Route? TargetRoute { get; set; }
    public RouteStop? TargetStop { get; set; }
}
