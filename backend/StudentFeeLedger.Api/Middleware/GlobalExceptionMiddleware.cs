using System.Text.Json;
using Microsoft.AspNetCore.Http;
using StudentFeeLedger.Api.Contracts.Common;
using StudentFeeLedger.Api.Domain.Exceptions;

namespace StudentFeeLedger.Api.Middleware;

public sealed class GlobalExceptionMiddleware
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly RequestDelegate _next;
    private readonly ILogger<GlobalExceptionMiddleware> _logger;

    public GlobalExceptionMiddleware(
        RequestDelegate next,
        ILogger<GlobalExceptionMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (AppDomainException ex)
        {
            _logger.LogWarning(
                ex,
                "Handled application exception {ErrorCode} with status {StatusCode} on {Method} {Path}",
                ex.ErrorCode,
                ex.StatusCode,
                context.Request.Method,
                context.Request.Path);

            await WriteErrorAsync(context, ex.StatusCode, ex.ErrorCode, ex.Message, ex.Details);
        }
        catch (BadHttpRequestException ex)
        {
            _logger.LogWarning(ex, "Malformed HTTP request on {Method} {Path}", context.Request.Method, context.Request.Path);
            await WriteErrorAsync(
                context,
                StatusCodes.Status400BadRequest,
                "INVALID_INPUT",
                "Invalid request payload.");
        }
        catch (OperationCanceledException) when (context.RequestAborted.IsCancellationRequested)
        {
            _logger.LogInformation("Request aborted by client on {Method} {Path}", context.Request.Method, context.Request.Path);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unhandled exception on {Method} {Path}", context.Request.Method, context.Request.Path);
            await WriteErrorAsync(
                context,
                StatusCodes.Status500InternalServerError,
                "INTERNAL_SERVER_ERROR",
                "An unexpected internal error occurred.");
        }
    }

    private static async Task WriteErrorAsync(
        HttpContext context,
        int statusCode,
        string code,
        string message,
        object? details = null)
    {
        if (context.Response.HasStarted)
        {
            return;
        }

        context.Response.StatusCode = statusCode;
        context.Response.ContentType = "application/json";

        var payload = new ApiErrorResponse(new ApiErrorBody(code, message, details));
        await context.Response.WriteAsync(JsonSerializer.Serialize(payload, JsonOptions));
    }
}
