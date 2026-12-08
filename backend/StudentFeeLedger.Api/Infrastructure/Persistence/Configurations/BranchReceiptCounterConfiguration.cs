using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using StudentFeeLedger.Api.Domain.Entities;

namespace StudentFeeLedger.Api.Infrastructure.Persistence.Configurations;

public sealed class BranchReceiptCounterConfiguration : IEntityTypeConfiguration<BranchReceiptCounter>
{
    public void Configure(EntityTypeBuilder<BranchReceiptCounter> builder)
    {
        builder.ToTable("branch_receipt_counters", table =>
        {
            table.HasCheckConstraint(
                "ck_branch_receipt_counters_range",
                "last_number >= 0 AND last_number <= 99999999");
        });

        builder.HasKey(e => e.BranchId);

        builder.Property(e => e.BranchId)
            .HasColumnName("branch_id")
            .HasColumnType("bigint")
            .ValueGeneratedNever();

        builder.Property(e => e.LastNumber)
            .HasColumnName("last_number")
            .HasColumnType("bigint")
            .HasDefaultValue(0L)
            .IsRequired();

        builder.HasOne(e => e.Branch)
            .WithOne(b => b.ReceiptCounter)
            .HasForeignKey<BranchReceiptCounter>(e => e.BranchId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
