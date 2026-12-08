using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using StudentFeeLedger.Api.Domain.Entities;

namespace StudentFeeLedger.Api.Infrastructure.Persistence.Configurations;

public sealed class EnrollmentConfiguration : IEntityTypeConfiguration<Enrollment>
{
    public void Configure(EntityTypeBuilder<Enrollment> builder)
    {
        builder.ToTable("enrollments", table =>
        {
            table.HasCheckConstraint(
                "ck_enrollments_discount_range",
                "discount_percent >= 0 AND discount_percent <= 100");
            table.HasCheckConstraint(
                "ck_enrollments_totals",
                "total_fee > 0 AND total_discount >= 0 AND total_discount <= total_fee AND total_payable = total_fee - total_discount");
        });

        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).HasColumnName("id").UseIdentityByDefaultColumn();

        builder.Property(e => e.StudentId)
            .HasColumnName("student_id")
            .HasColumnType("bigint")
            .IsRequired();

        builder.Property(e => e.AdmissionBranchId)
            .HasColumnName("admission_branch_id")
            .HasColumnType("bigint")
            .IsRequired();

        builder.Property(e => e.ProgramId)
            .HasColumnName("program_id")
            .HasColumnType("bigint")
            .IsRequired();

        builder.Property(e => e.ProgramNameSnapshot)
            .HasColumnName("program_name_snapshot")
            .HasColumnType("varchar(150)")
            .HasMaxLength(150)
            .IsRequired();

        builder.Property(e => e.TotalFee)
            .HasColumnName("total_fee")
            .HasColumnType("bigint")
            .IsRequired();

        builder.Property(e => e.DiscountPercent)
            .HasColumnName("discount_percent")
            .HasColumnType("numeric(5,2)")
            .IsRequired();

        builder.Property(e => e.TotalDiscount)
            .HasColumnName("total_discount")
            .HasColumnType("bigint")
            .IsRequired();

        builder.Property(e => e.TotalPayable)
            .HasColumnName("total_payable")
            .HasColumnType("bigint")
            .IsRequired();

        builder.Property(e => e.EnrolledAt)
            .HasColumnName("enrolled_at")
            .HasColumnType("timestamptz")
            .IsRequired();

        builder.HasIndex(e => e.StudentId)
            .IsUnique()
            .HasDatabaseName("uq_enrollments_student_id");

        builder.HasIndex(e => new { e.AdmissionBranchId, e.ProgramId })
            .HasDatabaseName("ix_enrollments_admission_branch_program");

        builder.HasOne(e => e.Student)
            .WithOne(s => s.Enrollment)
            .HasForeignKey<Enrollment>(e => e.StudentId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(e => e.AdmissionBranch)
            .WithMany()
            .HasForeignKey(e => e.AdmissionBranchId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(e => e.Program)
            .WithMany()
            .HasForeignKey(e => e.ProgramId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
