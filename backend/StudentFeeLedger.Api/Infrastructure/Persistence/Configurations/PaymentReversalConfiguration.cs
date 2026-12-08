using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using StudentFeeLedger.Api.Domain.Entities;

namespace StudentFeeLedger.Api.Infrastructure.Persistence.Configurations;

public sealed class PaymentReversalConfiguration : IEntityTypeConfiguration<PaymentReversal>
{
    public void Configure(EntityTypeBuilder<PaymentReversal> builder)
    {
        builder.ToTable("payment_reversals", table =>
        {
            table.HasCheckConstraint("ck_payment_reversals_amount_positive", "amount > 0");
            table.HasCheckConstraint("ck_payment_reversals_reason_nonblank", "length(btrim(reason)) > 0");
        });

        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).HasColumnName("id").UseIdentityByDefaultColumn();

        builder.Property(e => e.PaymentId)
            .HasColumnName("payment_id")
            .HasColumnType("bigint")
            .IsRequired();

        builder.Property(e => e.StudentId)
            .HasColumnName("student_id")
            .HasColumnType("bigint")
            .IsRequired();

        builder.Property(e => e.EnrollmentId)
            .HasColumnName("enrollment_id")
            .HasColumnType("bigint")
            .IsRequired();

        builder.Property(e => e.OriginalBranchId)
            .HasColumnName("original_branch_id")
            .HasColumnType("bigint")
            .IsRequired();

        builder.Property(e => e.Amount)
            .HasColumnName("amount")
            .HasColumnType("bigint")
            .IsRequired();

        builder.Property(e => e.Reason)
            .HasColumnName("reason")
            .HasColumnType("text")
            .IsRequired();

        builder.Property(e => e.ReversedAt)
            .HasColumnName("reversed_at")
            .HasColumnType("timestamptz")
            .IsRequired();

        builder.HasIndex(e => e.PaymentId)
            .IsUnique()
            .HasDatabaseName("uq_payment_reversals_payment_id");

        builder.HasIndex(e => e.EnrollmentId)
            .HasDatabaseName("ix_payment_reversals_enrollment_id");

        builder.HasIndex(e => new { e.OriginalBranchId, e.ReversedAt })
            .HasDatabaseName("ix_payment_reversals_branch_reversed_at");

        builder.HasOne(e => e.Payment)
            .WithOne(p => p.Reversal)
            .HasForeignKey<PaymentReversal>(e => e.PaymentId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(e => e.Student)
            .WithMany()
            .HasForeignKey(e => e.StudentId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(e => e.Enrollment)
            .WithMany(en => en.Reversals)
            .HasForeignKey(e => e.EnrollmentId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(e => e.OriginalBranch)
            .WithMany()
            .HasForeignKey(e => e.OriginalBranchId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
