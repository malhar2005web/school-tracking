using SchoolTrack.Domain.Common;

namespace SchoolTrack.Domain.Entities;

/// <summary>
/// Persisted multi-bus route optimization proposal created by OR-Tools + OSRM.
/// Remains in PendingApproval state until an Admin explicitly reviews and locks/publishes it.
/// </summary>
public sealed class RouteOptimizationProposal : TenantEntity
{
    public string Shift { get; set; } = "Morning";
    public string ObjectiveMode { get; set; } = "MinTimeBalanced";
    public bool AllowCrossBusTransfer { get; set; } = true;
    public bool EnforceStrictCapacity { get; set; } = true;
    public string Status { get; set; } = "PendingApproval"; // PendingApproval, ApprovedAndLocked, Superseded
    public string ProposalJson { get; set; } = "{}";
    public double TotalFleetDurationMinutes { get; set; }
    public double TotalFleetDistanceKm { get; set; }
    public int TransfersCount { get; set; }
    public Guid CreatedByUserId { get; set; }
    public DateTimeOffset? ApprovedAtUtc { get; set; }
    public Guid? ApprovedByUserId { get; set; }
}
