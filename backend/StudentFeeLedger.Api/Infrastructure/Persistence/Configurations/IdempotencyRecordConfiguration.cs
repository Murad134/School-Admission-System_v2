using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using StudentFeeLedger.Api.Domain.Entities;

namespace StudentFeeLedger.Api.Infrastructure.Persistence.Configurations;

public sealed class IdempotencyRecordConfiguration : IEntityTypeConfiguration<IdempotencyRecord>
{
    public void Configure(EntityTypeBuilder<IdempotencyRecord> builder)
    {
        builder.ToTable("idempotency_records", table =>
        {
            table.HasCheckConstraint(
                "ck_idempotency_nonblank",
                "length(btrim(operation_type)) > 0 AND length(btrim(resource_id)) > 0 AND length(btrim(idempotency_key)) > 0");
        });

        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).HasColumnName("id").UseIdentityByDefaultColumn();

        builder.Property(e => e.OperationType)
            .HasColumnName("operation_type")
            .HasColumnType("varchar(50)")
            .HasMaxLength(50)
            .IsRequired();

        builder.Property(e => e.ResourceId)
            .HasColumnName("resource_id")
            .HasColumnType("varchar(100)")
            .HasMaxLength(100)
            .IsRequired();

        builder.Property(e => e.IdempotencyKey)
            .HasColumnName("idempotency_key")
            .HasColumnType("varchar(128)")
            .HasMaxLength(128)
            .IsRequired();

        builder.Property(e => e.RequestHash)
            .HasColumnName("request_hash")
            .HasColumnType("char(64)")
            .HasMaxLength(64)
            .IsRequired();

        builder.Property(e => e.StatusCode)
            .HasColumnName("status_code")
            .HasColumnType("integer")
            .IsRequired();

        builder.Property(e => e.ResponseBody)
            .HasColumnName("response_body")
            .HasColumnType("jsonb")
            .IsRequired();

        builder.Property(e => e.CreatedAt)
            .HasColumnName("created_at")
            .HasColumnType("timestamptz")
            .IsRequired();

        builder.HasIndex(e => new { e.OperationType, e.ResourceId, e.IdempotencyKey })
            .IsUnique()
            .HasDatabaseName("uq_idempotency_scope_key");

        builder.HasIndex(e => e.CreatedAt)
            .HasDatabaseName("ix_idempotency_created_at");
    }
}
