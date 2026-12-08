namespace StudentFeeLedger.Api.Contracts.Health;

public sealed record HealthResponse(
    string Status,
    string Service,
    DateTimeOffset TimestampUtc,
    HealthDependencyStatus Postgres,
    HealthDependencyStatus Redis);

public sealed record HealthDependencyStatus(
    string Status,
    string? Detail = null);
