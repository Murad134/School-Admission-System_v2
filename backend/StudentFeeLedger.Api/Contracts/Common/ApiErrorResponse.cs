namespace StudentFeeLedger.Api.Contracts.Common;

public sealed record ApiErrorResponse(ApiErrorBody Error);

public sealed record ApiErrorBody(
    string Code,
    string Message,
    object? Details = null);
