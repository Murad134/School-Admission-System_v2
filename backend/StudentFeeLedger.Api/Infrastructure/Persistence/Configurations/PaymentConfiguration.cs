using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using StudentFeeLedger.Api.Domain.Entities;

namespace StudentFeeLedger.Api.Infrastructure.Persistence.Configurations;

public sealed class PaymentConfiguration : IEntityTypeConfiguration<Payment>
{
    public void Configure(EntityTypeBuilder<Payment> builder)
    {
        builder.ToTable("payments", table =>
        {
            table.HasCheckConstraint("ck_payments_amount_positive", "amount > 0");
            table.HasCheckConstraint("ck_payments_receipt_digits", "receipt_number ~ '^[0-9]{10}$'");
        });

        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).HasColumnName("id").UseIdentityByDefaultColumn();

        builder.Property(e => e.StudentId)
            .HasColumnName("student_id")
            .HasColumnType("bigint")
            .IsRequired();

        builder.Property(e => e.EnrollmentId)
            .HasColumnName("enrollment_id")
            .HasColumnType("bigint")
            .IsRequired();

        builder.Property(e => e.ReceivingBranchId)
            .HasColumnName("receiving_branch_id")
            .HasColumnType("bigint")
            .IsRequired();

        builder.Property(e => e.ReceiptNumber)
            .HasColumnName("receipt_number")
            .HasColumnType("varchar(10)")
            .HasMaxLength(10)
            .IsRequired();

        builder.Property(e => e.Amount)
            .HasColumnName("amount")
            .HasColumnType("bigint")
            .IsRequired();

        builder.Property(e => e.ReceivedAt)
            .HasColumnName("received_at")
            .HasColumnType("timestamptz")
            .IsRequired();

        builder.Property(e => e.CreatedAt)
            .HasColumnName("created_at")
            .HasColumnType("timestamptz")
            .IsRequired();

        builder.HasIndex(e => e.ReceiptNumber)
            .IsUnique()
            .HasDatabaseName("uq_payments_receipt_number");

        builder.HasIndex(e => e.EnrollmentId)
            .HasDatabaseName("ix_payments_enrollment_id");

        builder.HasIndex(e => e.StudentId)
            .HasDatabaseName("ix_payments_student_id");

        builder.HasIndex(e => new { e.ReceivingBranchId, e.ReceivedAt })
            .HasDatabaseName("ix_payments_branch_received_at");

        builder.HasOne(e => e.Student)
            .WithMany()
            .HasForeignKey(e => e.StudentId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(e => e.Enrollment)
            .WithMany(en => en.Payments)
            .HasForeignKey(e => e.EnrollmentId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(e => e.ReceivingBranch)
            .WithMany()
            .HasForeignKey(e => e.ReceivingBranchId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
