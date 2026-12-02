using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SchoolTrack.Domain.Entities;

namespace SchoolTrack.Infrastructure.Persistence.Configurations;

public sealed class ScanAuditLogConfiguration : IEntityTypeConfiguration<ScanAuditLog>
{
    public void Configure(EntityTypeBuilder<ScanAuditLog> builder)
    {
        builder.ToTable("scan_audit_logs");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(x => x.SchoolId).HasColumnName("school_id").IsRequired();
        builder.Property(x => x.StudentId).HasColumnName("student_id");
        builder.Property(x => x.BusId).HasColumnName("bus_id");
        builder.Property(x => x.DriverId).HasColumnName("driver_id");
        builder.Property(x => x.TripId).HasColumnName("trip_id");

        builder.Property(x => x.TokenHash).HasColumnName("token_hash").HasMaxLength(128).IsRequired();
        builder.Property(x => x.TokenHint).HasColumnName("token_hint").HasMaxLength(32).IsRequired();
        builder.Property(x => x.EventType).HasColumnName("event_type").HasMaxLength(30).IsRequired();
        builder.Property(x => x.ScanStatus).HasColumnName("scan_status").HasMaxLength(50).IsRequired();
        builder.Property(x => x.FailureReason).HasColumnName("failure_reason").HasMaxLength(500);
        builder.Property(x => x.Latitude).HasColumnName("latitude").HasPrecision(10, 7);
        builder.Property(x => x.Longitude).HasColumnName("longitude").HasPrecision(10, 7);
        builder.Property(x => x.DeviceId).HasColumnName("device_id").HasMaxLength(100);
        builder.Property(x => x.IpAddress).HasColumnName("ip_address").HasMaxLength(64);
        builder.Property(x => x.AttemptedAt).HasColumnName("attempted_at").HasColumnType("timestamptz").IsRequired();

        builder.Property(x => x.CreatedAt).HasColumnName("created_at").HasColumnType("timestamptz").IsRequired();
        builder.Property(x => x.UpdatedAt).HasColumnName("updated_at").HasColumnType("timestamptz");

        builder.HasIndex(x => new { x.SchoolId, x.AttemptedAt }).HasDatabaseName("ix_scan_audit_logs_school_attempted_at");
        builder.HasIndex(x => new { x.BusId, x.AttemptedAt }).HasDatabaseName("ix_scan_audit_logs_bus_attempted_at");
        builder.HasIndex(x => new { x.DriverId, x.AttemptedAt }).HasDatabaseName("ix_scan_audit_logs_driver_attempted_at");

        builder.HasOne(x => x.Student).WithMany().HasForeignKey(x => x.StudentId).OnDelete(DeleteBehavior.SetNull);
        builder.HasOne(x => x.Bus).WithMany().HasForeignKey(x => x.BusId).OnDelete(DeleteBehavior.SetNull);
        builder.HasOne(x => x.Driver).WithMany().HasForeignKey(x => x.DriverId).OnDelete(DeleteBehavior.SetNull);
        builder.HasOne(x => x.Trip).WithMany().HasForeignKey(x => x.TripId).OnDelete(DeleteBehavior.SetNull);
    }
}
