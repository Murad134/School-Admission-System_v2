using Microsoft.EntityFrameworkCore;
using StudentFeeLedger.Api.Application.Interfaces;
using StudentFeeLedger.Api.Contracts.Health;
using StudentFeeLedger.Api.Infrastructure.Caching;
using StudentFeeLedger.Api.Infrastructure.Persistence;

namespace StudentFeeLedger.Api.Infrastructure.Health;

public sealed class HealthCheckService : IHealthCheckService
{
    private readonly AppDbContext _dbContext;
    private readonly RedisConnectionProvider _redisProvider;
    private readonly ILogger<HealthCheckService> _logger;

    public HealthCheckService(
        AppDbContext dbContext,
        RedisConnectionProvider redisProvider,
        ILogger<HealthCheckService> logger)
    {
        _dbContext = dbContext;
        _redisProvider = redisProvider;
        _logger = logger;
    }

    public async Task<HealthResponse> CheckAsync(CancellationToken cancellationToken)
    {
        var postgresStatus = await CheckPostgresAsync(cancellationToken);
        var redisStatus = await CheckRedisAsync();

        var overallStatus = postgresStatus.Status == "Healthy"
            ? (redisStatus.Status == "Healthy" ? "Healthy" : "Degraded")
            : "Unhealthy";

        return new HealthResponse(
            Status: overallStatus,
            Service: "StudentFeeLedger.Api",
            TimestampUtc: DateTimeOffset.UtcNow,
            Postgres: postgresStatus,
            Redis: redisStatus);
    }

    private async Task<HealthDependencyStatus> CheckPostgresAsync(CancellationToken cancellationToken)
    {
        try
        {
            await _dbContext.Database.ExecuteSqlRawAsync("SELECT 1", cancellationToken);
            return new HealthDependencyStatus("Healthy");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "PostgreSQL health check failed.");
            return new HealthDependencyStatus("Unhealthy", "PostgreSQL connection failed.");
        }
    }

    private async Task<HealthDependencyStatus> CheckRedisAsync()
    {
        try
        {
            var connection = _redisProvider.TryGetConnection();
            if (connection is null || !connection.IsConnected)
            {
                return new HealthDependencyStatus("Degraded", "Redis unavailable; PostgreSQL fallback active.");
            }

            var latency = await connection.GetDatabase().PingAsync();
            return new HealthDependencyStatus("Healthy", $"PING {latency.TotalMilliseconds:F1} ms");
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Redis health check degraded.");
            return new HealthDependencyStatus("Degraded", "Redis unavailable; PostgreSQL fallback active.");
        }
    }
}
