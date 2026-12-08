using Microsoft.EntityFrameworkCore;

namespace StudentFeeLedger.Api.Infrastructure.Persistence;

/// <summary>
/// Primary EF Core database context for PostgreSQL.
/// Entity configurations and migrations are added in subsequent phases.
/// </summary>
public sealed class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options)
        : base(options)
    {
    }
}
