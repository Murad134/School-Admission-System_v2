using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.OpenApi.Models;
using StudentFeeLedger.Api.Application.Interfaces;
using StudentFeeLedger.Api.Application.Services;
using StudentFeeLedger.Api.Infrastructure.Caching;
using StudentFeeLedger.Api.Infrastructure.Health;
using StudentFeeLedger.Api.Infrastructure.Persistence;
using StudentFeeLedger.Api.Validators;

namespace StudentFeeLedger.Api.Configuration;

public static class DependencyInjection
{
    public const string FrontendCorsPolicy = "FrontendCorsPolicy";

    public static IServiceCollection AddApplicationServices(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var postgresConnectionString = ResolvePostgresConnectionString(configuration);
        var redisConnectionString = ResolveRedisConnectionString(configuration);
        var allowedOrigins = ResolveAllowedCorsOrigins(configuration);

        services.AddDbContext<AppDbContext>(options =>
            options.UseNpgsql(postgresConnectionString));

        services.AddSingleton(sp => new RedisConnectionProvider(
            redisConnectionString,
            sp.GetRequiredService<ILogger<RedisConnectionProvider>>()));

        services.AddScoped<IHealthCheckService, HealthCheckService>();
        services.AddScoped<IBranchService, BranchService>();
        services.AddScoped<IProgramService, ProgramService>();
        services.AddScoped<IAdmissionService, AdmissionService>();

        services.AddCors(options =>
        {
            options.AddPolicy(FrontendCorsPolicy, policy =>
            {
                if (allowedOrigins.Length == 0 || allowedOrigins.Contains("*"))
                {
                    policy.AllowAnyOrigin().AllowAnyHeader().AllowAnyMethod();
                }
                else
                {
                    policy.WithOrigins(allowedOrigins).AllowAnyHeader().AllowAnyMethod();
                }
            });
        });

        services.AddControllers()
            .ConfigureApiBehaviorOptions(options =>
            {
                options.InvalidModelStateResponseFactory = ValidationResponseFactory.CreateInvalidModelResponse;
            });

        services.AddEndpointsApiExplorer();
        services.AddSwaggerGen(options =>
        {
            options.SwaggerDoc("v1", new OpenApiInfo
            {
                Title = "Student Fee & Due Ledger API",
                Version = "v1",
                Description = "Onnorokom Projukti Limited — Student Fee & Due Ledger Backend API"
            });
        });

        return services;
    }

    public static string ResolvePostgresConnectionString(IConfiguration configuration)
    {
        var envDirect = Environment.GetEnvironmentVariable("POSTGRES_CONNECTION_STRING");
        if (!string.IsNullOrWhiteSpace(envDirect))
        {
            return envDirect;
        }

        var configured = configuration.GetConnectionString("PostgreSql");
        if (!string.IsNullOrWhiteSpace(configured))
        {
            return configured;
        }

        throw new InvalidOperationException(
            "PostgreSQL connection string is missing. Set POSTGRES_CONNECTION_STRING or ConnectionStrings:PostgreSql.");
    }

    public static string ResolveRedisConnectionString(IConfiguration configuration)
    {
        var envDirect = Environment.GetEnvironmentVariable("REDIS_CONNECTION_STRING");
        if (!string.IsNullOrWhiteSpace(envDirect))
        {
            return envDirect;
        }

        return configuration.GetConnectionString("Redis") ?? string.Empty;
    }

    public static string[] ResolveAllowedCorsOrigins(IConfiguration configuration)
    {
        var envOrigins = Environment.GetEnvironmentVariable("CORS_ALLOWED_ORIGINS");
        if (!string.IsNullOrWhiteSpace(envOrigins))
        {
            return envOrigins
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        }

        return configuration.GetSection("Cors:AllowedOrigins").Get<string[]>()
            ?? ["http://localhost:5173"];
    }
}
