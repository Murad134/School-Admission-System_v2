using Microsoft.AspNetCore.Mvc;
using StudentFeeLedger.Api.Contracts.Common;

namespace StudentFeeLedger.Api.Validators;

public static class ValidationResponseFactory
{
    public static IActionResult CreateInvalidModelResponse(ActionContext context)
    {
        var errors = context.ModelState
            .Where(kvp => kvp.Value?.Errors.Count > 0)
            .ToDictionary(
                kvp => kvp.Key,
                kvp => kvp.Value!.Errors.Select(e =>
                    string.IsNullOrWhiteSpace(e.ErrorMessage) ? "Invalid value." : e.ErrorMessage).ToArray());

        var payload = new ApiErrorResponse(new ApiErrorBody(
            Code: "VALIDATION_ERROR",
            Message: "One or more validation errors occurred.",
            Details: errors));

        return new BadRequestObjectResult(payload);
    }
}
