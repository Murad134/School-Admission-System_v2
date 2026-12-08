using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using StudentFeeLedger.Api.Configuration;
using StudentFeeLedger.Api.Contracts.Common;
using StudentFeeLedger.Api.Domain.Exceptions;
using StudentFeeLedger.Api.Middleware;
using Xunit;

namespace StudentFeeLedger.Tests.Unit;

public sealed class FoundationTests
{
    [Fact]
    public async Task GlobalExceptionMiddleware_MapsDomainExceptionToExpectedJsonEnvelope()
    {
        var context = new DefaultHttpContext();
        context.Response.Body = new MemoryStream();

        var middleware = new GlobalExceptionMiddleware(
            _ => throw new UnprocessableAppException("PAYMENT_EXCEEDS_DUE", "Payment exceeds due.", new { currentDue = 1000 }),
            NullLogger<GlobalExceptionMiddleware>.Instance);

        await middleware.InvokeAsync(context);

        Assert.Equal(StatusCodes.Status422UnprocessableEntity, context.Response.StatusCode);
        Assert.Equal("application/json", context.Response.ContentType);

        context.Response.Body.Position = 0;
        var parsed = await JsonSerializer.DeserializeAsync<ApiErrorResponse>(
            context.Response.Body,
            new JsonSerializerOptions(JsonSerializerDefaults.Web));

        Assert.NotNull(parsed);
        Assert.Equal("PAYMENT_EXCEEDS_DUE", parsed.Error.Code);
        Assert.Equal("Payment exceeds due.", parsed.Error.Message);
    }

    [Fact]
    public async Task GlobalExceptionMiddleware_MapsUnhandledExceptionTo500()
    {
        var context = new DefaultHttpContext();
        context.Response.Body = new MemoryStream();

        var middleware = new GlobalExceptionMiddleware(
            _ => throw new InvalidOperationException("Unexpected boom"),
            NullLogger<GlobalExceptionMiddleware>.Instance);

        await middleware.InvokeAsync(context);

        Assert.Equal(StatusCodes.Status500InternalServerError, context.Response.StatusCode);

        context.Response.Body.Position = 0;
        var parsed = await JsonSerializer.DeserializeAsync<ApiErrorResponse>(
            context.Response.Body,
            new JsonSerializerOptions(JsonSerializerDefaults.Web));

        Assert.NotNull(parsed);
        Assert.Equal("INTERNAL_SERVER_ERROR", parsed.Error.Code);
    }

    [Fact]
    public void DependencyInjection_ResolvesConnectionStringsFromConfiguration()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:PostgreSql"] = "Host=db;Port=5432;Database=test;Username=u;Password=p",
                ["ConnectionStrings:Redis"] = "redis:6379,abortConnect=false",
                ["Cors:AllowedOrigins:0"] = "http://localhost:5173"
            })
            .Build();

        var pg = DependencyInjection.ResolvePostgresConnectionString(config);
        var redis = DependencyInjection.ResolveRedisConnectionString(config);
        var origins = DependencyInjection.ResolveAllowedCorsOrigins(config);

        Assert.Contains("Database=test", pg);
        Assert.Contains("redis:6379", redis);
        Assert.Equal(["http://localhost:5173"], origins);
    }
}
