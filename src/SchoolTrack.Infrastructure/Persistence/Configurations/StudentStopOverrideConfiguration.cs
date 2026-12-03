using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SchoolTrack.Domain.Entities;

namespace SchoolTrack.Infrastructure.Persistence.Configurations;

public sealed class StudentStopOverrideConfiguration : IEntityTypeConfiguration<StudentStopOverride>
{
    public void Configure(EntityTypeBuilder<StudentStopOverride> builder)
    {
        builder.ToTable("student_stop_overrides");

        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(x => x.SchoolId).HasColumnName("school_id").IsRequired();
        builder.Property(x => x.StudentId).HasColumnName("student_id").IsRequired();
        builder.Property(x => x.RequestedByParentId).HasColumnName("requested_by_parent_id").IsRequired();
        builder.Property(x => x.Shift).HasColumnName("shift").HasMaxLength(20).IsRequired();
        builder.Property(x => x.ServiceDate).HasColumnName("service_date").HasColumnType("date").IsRequired();

        builder.Property(x => x.OriginalBusId).HasColumnName("original_bus_id").IsRequired();
        builder.Property(x => x.OriginalStopId).HasColumnName("original_stop_id");
        builder.Property(x => x.TargetBusId).HasColumnName("target_bus_id").IsRequired();
        builder.Property(x => x.TargetRouteId).HasColumnName("target_route_id").IsRequired();
        builder.Property(x => x.TargetStopId).HasColumnName("target_stop_id").IsRequired();

        builder.Property(x => x.StopNameSnapshot).HasColumnName("stop_name_snapshot").HasMaxLength(200).IsRequired();
        builder.Property(x => x.StopSequenceSnapshot).HasColumnName("stop_sequence_snapshot").IsRequired();
        builder.Property(x => x.StopLatitudeSnapshot).HasColumnName("stop_latitude_snapshot").HasPrecision(10, 7).IsRequired();
        builder.Property(x => x.StopLongitudeSnapshot).HasColumnName("stop_longitude_snapshot").HasPrecision(10, 7).IsRequired();

        builder.Property(x => x.Reason).HasColumnName("reason").HasMaxLength(300);
        builder.Property(x => x.IsActive).HasColumnName("is_active").HasDefaultValue(true).IsRequired();

        builder.Property(x => x.CreatedAt).HasColumnName("created_at").HasColumnType("timestamptz").IsRequired();
        builder.Property(x => x.UpdatedAt).HasColumnName("updated_at").HasColumnType("timestamptz");

        builder.HasIndex(x => new { x.SchoolId, x.StudentId, x.ServiceDate, x.Shift, x.IsActive })
            .HasDatabaseName("ix_student_stop_overrides_student_shift");
        builder.HasIndex(x => new { x.SchoolId, x.TargetBusId, x.ServiceDate, x.Shift, x.IsActive })
            .HasDatabaseName("ix_student_stop_overrides_target_bus_shift");

        builder.HasOne(x => x.Student).WithMany().HasForeignKey(x => x.StudentId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(x => x.RequestedByParent).WithMany().HasForeignKey(x => x.RequestedByParentId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.OriginalBus).WithMany().HasForeignKey(x => x.OriginalBusId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.TargetBus).WithMany().HasForeignKey(x => x.TargetBusId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.TargetRoute).WithMany().HasForeignKey(x => x.TargetRouteId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.TargetStop).WithMany().HasForeignKey(x => x.TargetStopId).OnDelete(DeleteBehavior.Restrict);
    }
}
