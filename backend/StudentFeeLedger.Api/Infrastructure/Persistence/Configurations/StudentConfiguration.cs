using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using StudentFeeLedger.Api.Domain.Entities;

namespace StudentFeeLedger.Api.Infrastructure.Persistence.Configurations;

public sealed class StudentConfiguration : IEntityTypeConfiguration<Student>
{
    public void Configure(EntityTypeBuilder<Student> builder)
    {
        builder.ToTable("students", table =>
        {
            table.HasCheckConstraint("ck_students_name_nonblank", "length(btrim(name)) > 0");
            table.HasCheckConstraint("ck_students_mobile_nonblank", "length(btrim(mobile_number)) > 0");
        });

        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).HasColumnName("id").UseIdentityByDefaultColumn();

        builder.Property(e => e.Name)
            .HasColumnName("name")
            .HasColumnType("varchar(150)")
            .HasMaxLength(150)
            .IsRequired();

        builder.Property(e => e.MobileNumber)
            .HasColumnName("mobile_number")
            .HasColumnType("varchar(30)")
            .HasMaxLength(30)
            .IsRequired();

        builder.Property(e => e.CreatedAt)
            .HasColumnName("created_at")
            .HasColumnType("timestamptz")
            .IsRequired();

        builder.HasIndex(e => e.MobileNumber)
            .IsUnique()
            .HasDatabaseName("uq_students_mobile_number");

        builder.HasIndex(e => e.Name)
            .HasDatabaseName("ix_students_name");
    }
}
