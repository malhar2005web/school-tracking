using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SchoolTrack.Domain.Entities;

namespace SchoolTrack.Infrastructure.Persistence.Configurations;

public sealed class StudentConfiguration : IEntityTypeConfiguration<Student>
{
    public void Configure(EntityTypeBuilder<Student> builder)
    {
        builder.ToTable("students");

        builder.HasKey(s => s.Id);
        builder.Property(s => s.Id).HasColumnName("id").ValueGeneratedNever();
        builder.Property(s => s.SchoolId).HasColumnName("school_id").IsRequired();
        builder.Property(s => s.ClassId).HasColumnName("class_id").IsRequired();
        builder.Property(s => s.ParentId).HasColumnName("parent_id");

        builder.Property(s => s.AdmissionNumber).HasColumnName("admission_number").HasMaxLength(50).IsRequired();
        builder.Property(s => s.RollNumber).HasColumnName("roll_number").HasMaxLength(50);
        builder.Property(s => s.FirstName).HasColumnName("first_name").HasMaxLength(100).IsRequired();
        builder.Property(s => s.LastName).HasColumnName("last_name").HasMaxLength(100).IsRequired();
        builder.Property(s => s.PhotoUrl).HasColumnName("photo_url").HasMaxLength(500);
        builder.Property(s => s.Gender).HasColumnName("gender").HasMaxLength(20);
        builder.Property(s => s.DateOfBirth).HasColumnName("date_of_birth").HasColumnType("timestamptz");
        builder.Property(s => s.EmergencyContactPhone).HasColumnName("emergency_contact_phone").HasMaxLength(50);
        builder.Property(s => s.SeatNumber).HasColumnName("seat_number").HasMaxLength(20);
        builder.Property(s => s.BusId).HasColumnName("bus_id");
        builder.Property(s => s.AssignedRouteId).HasColumnName("assigned_route_id");
        builder.Property(s => s.AssignedStopId).HasColumnName("assigned_stop_id");
        builder.Property(s => s.BarcodeTokenHash).HasColumnName("barcode_token_hash").HasMaxLength(128);
        builder.Property(s => s.BarcodeTokenEncrypted).HasColumnName("barcode_token_encrypted").HasMaxLength(512);
        builder.Property(s => s.BarcodeTokenIssuedAt).HasColumnName("barcode_token_issued_at").HasColumnType("timestamptz");
        builder.Property(s => s.BarcodeTokenExpiresAt).HasColumnName("barcode_token_expires_at").HasColumnType("timestamptz");
        builder.Property(s => s.IsBarcodeTokenRevoked).HasColumnName("is_barcode_token_revoked").HasDefaultValue(false).IsRequired();
        builder.Property(s => s.Status).HasColumnName("status").HasMaxLength(30).HasDefaultValue("Active").IsRequired();
        builder.Property(s => s.IsActive).HasColumnName("is_active").HasDefaultValue(true).IsRequired();

        builder.Property(s => s.CreatedAt).HasColumnName("created_at").HasColumnType("timestamptz").IsRequired();
        builder.Property(s => s.UpdatedAt).HasColumnName("updated_at").HasColumnType("timestamptz");

        builder.HasIndex(s => new { s.SchoolId, s.AdmissionNumber })
            .IsUnique()
            .HasDatabaseName("ix_students_school_admission_number");

        builder.HasIndex(s => s.BarcodeTokenHash)
            .IsUnique()
            .HasFilter("barcode_token_hash IS NOT NULL")
            .HasDatabaseName("ix_students_barcode_token_hash");

        builder.HasIndex(s => s.ParentId).HasDatabaseName("ix_students_parent_id");
        builder.HasIndex(s => s.BusId).HasDatabaseName("ix_students_bus_id");

        builder.HasOne(s => s.Class)
            .WithMany(c => c.Students)
            .HasForeignKey(s => s.ClassId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(s => s.PrimaryParent)
            .WithMany(p => p.PrimaryStudents)
            .HasForeignKey(s => s.ParentId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasOne(s => s.AssignedBus)
            .WithMany(b => b.AssignedStudents)
            .HasForeignKey(s => s.BusId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}

