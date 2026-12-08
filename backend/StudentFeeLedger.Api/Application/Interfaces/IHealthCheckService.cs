using StudentFeeLedger.Api.Contracts.Health;

namespace StudentFeeLedger.Api.Application.Interfaces;

public interface IHealthCheckService
{
    Task<HealthResponse> CheckAsync(CancellationToken cancellationToken);
}
