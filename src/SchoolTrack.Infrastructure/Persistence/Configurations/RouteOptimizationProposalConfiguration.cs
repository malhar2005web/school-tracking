using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SchoolTrack.Domain.Entities;

namespace SchoolTrack.Infrastructure.Persistence.Configurations;

public sealed class RouteOptimizationProposalConfiguration : IEntityTypeConfiguration<RouteOptimizationProposal>
{
    public void Configure(EntityTypeBuilder<RouteOptimizationProposal> builder)
    {
        builder.ToTable("route_optimization_proposals");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(x => x.SchoolId).HasColumnName("school_id").IsRequired();
        builder.Property(x => x.Shift).HasColumnName("shift").HasMaxLength(20).IsRequired();
        builder.Property(x => x.ObjectiveMode).HasColumnName("objective_mode").HasMaxLength(40).IsRequired();
        builder.Property(x => x.AllowCrossBusTransfer).HasColumnName("allow_cross_bus_transfer").IsRequired();
        builder.Property(x => x.EnforceStrictCapacity).HasColumnName("enforce_strict_capacity").IsRequired();
        builder.Property(x => x.Status).HasColumnName("status").HasMaxLength(30).IsRequired();
        builder.Property(x => x.ProposalJson).HasColumnName("proposal_json").HasColumnType("text").IsRequired();
        builder.Property(x => x.TotalFleetDurationMinutes).HasColumnName("total_fleet_duration_minutes").IsRequired();
        builder.Property(x => x.TotalFleetDistanceKm).HasColumnName("total_fleet_distance_km").IsRequired();
        builder.Property(x => x.TransfersCount).HasColumnName("transfers_count").IsRequired();
        builder.Property(x => x.CreatedByUserId).HasColumnName("created_by_user_id").IsRequired();
        builder.Property(x => x.ApprovedAtUtc).HasColumnName("approved_at_utc").HasColumnType("timestamptz");
        builder.Property(x => x.ApprovedByUserId).HasColumnName("approved_by_user_id");
        builder.Property(x => x.CreatedAt).HasColumnName("created_at").HasColumnType("timestamptz").IsRequired();
        builder.Property(x => x.UpdatedAt).HasColumnName("updated_at").HasColumnType("timestamptz");

        builder.HasIndex(x => new { x.SchoolId, x.Status, x.CreatedAt })
            .HasDatabaseName("ix_route_optimization_proposals_school_status");
    }
}
