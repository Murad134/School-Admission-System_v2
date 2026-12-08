using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using StudentFeeLedger.Api.Domain.Entities;

namespace StudentFeeLedger.Api.Infrastructure.Persistence.Configurations;

public sealed class EnrollmentCourseConfiguration : IEntityTypeConfiguration<EnrollmentCourse>
{
    public void Configure(EntityTypeBuilder<EnrollmentCourse> builder)
    {
        builder.ToTable("enrollment_courses", table =>
        {
            table.HasCheckConstraint(
                "ck_enrollment_courses_amounts",
                "fee_snapshot > 0 AND allocated_discount >= 0 AND allocated_discount <= fee_snapshot AND payable_amount = fee_snapshot - allocated_discount");
        });

        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).HasColumnName("id").UseIdentityByDefaultColumn();

        builder.Property(e => e.EnrollmentId)
            .HasColumnName("enrollment_id")
            .HasColumnType("bigint")
            .IsRequired();

        builder.Property(e => e.CourseId)
            .HasColumnName("course_id")
            .HasColumnType("bigint")
            .IsRequired();

        builder.Property(e => e.CourseNameSnapshot)
            .HasColumnName("course_name_snapshot")
            .HasColumnType("varchar(150)")
            .HasMaxLength(150)
            .IsRequired();

        builder.Property(e => e.FeeSnapshot)
            .HasColumnName("fee_snapshot")
            .HasColumnType("bigint")
            .IsRequired();

        builder.Property(e => e.AllocatedDiscount)
            .HasColumnName("allocated_discount")
            .HasColumnType("bigint")
            .IsRequired();

        builder.Property(e => e.PayableAmount)
            .HasColumnName("payable_amount")
            .HasColumnType("bigint")
            .IsRequired();

        builder.HasIndex(e => new { e.EnrollmentId, e.CourseId })
            .IsUnique()
            .HasDatabaseName("uq_enrollment_courses_enrollment_course");

        builder.HasOne(e => e.Enrollment)
            .WithMany(en => en.Courses)
            .HasForeignKey(e => e.EnrollmentId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(e => e.Course)
            .WithMany()
            .HasForeignKey(e => e.CourseId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
