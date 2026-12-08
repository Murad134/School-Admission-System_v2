using StudentFeeLedger.Api.Contracts.Students;
using StudentFeeLedger.Api.Domain.Exceptions;

namespace StudentFeeLedger.Api.Validators;

public static class AdmissionValidators
{
    private const int MaxNameLength = 150;
    private const int MaxMobileLength = 30;

    public static (
        string Name,
        string MobileNumber,
        long BranchId,
        long ProgramId,
        IReadOnlyList<long> CourseIds,
        decimal DiscountPercent) ValidateEnroll(EnrollStudentRequest request)
    {
        if (request is null)
        {
            throw new ValidationAppException("INVALID_INPUT", "Request body is required.");
        }

        var errors = new Dictionary<string, string[]>();

        var name = request.Name?.Trim() ?? string.Empty;
        if (string.IsNullOrEmpty(name))
        {
            errors["name"] = ["Student name is required."];
        }
        else if (name.Length > MaxNameLength)
        {
            errors["name"] = [$"Student name must not exceed {MaxNameLength} characters."];
        }

        var mobile = request.MobileNumber?.Trim() ?? string.Empty;
        if (string.IsNullOrEmpty(mobile))
        {
            errors["mobileNumber"] = ["Mobile number is required."];
        }
        else if (mobile.Length > MaxMobileLength)
        {
            errors["mobileNumber"] = [$"Mobile number must not exceed {MaxMobileLength} characters."];
        }

        if (request.BranchId <= 0)
        {
            errors["branchId"] = ["Admission branch ID must be positive."];
        }

        if (request.ProgramId <= 0)
        {
            errors["programId"] = ["Program ID must be positive."];
        }

        if (request.CourseIds is null || request.CourseIds.Count == 0)
        {
            errors["courseIds"] = ["At least one course must be selected."];
        }
        else
        {
            var seenIds = new HashSet<long>();
            var hasInvalid = false;
            var hasDuplicate = false;

            foreach (var id in request.CourseIds)
            {
                if (id <= 0)
                {
                    hasInvalid = true;
                }
                else if (!seenIds.Add(id))
                {
                    hasDuplicate = true;
                }
            }

            if (hasInvalid)
            {
                errors["courseIds"] = ["All selected course IDs must be positive."];
            }
            else if (hasDuplicate)
            {
                errors["courseIds"] = ["Duplicate course IDs are not allowed."];
            }
        }

        if (request.DiscountPercent < 0m || request.DiscountPercent > 100m)
        {
            errors["discountPercent"] = ["Discount percent must be between 0 and 100."];
        }
        else if (decimal.Round(request.DiscountPercent, 2) != request.DiscountPercent)
        {
            errors["discountPercent"] = ["Discount percent cannot have more than two decimal places."];
        }

        if (errors.Count > 0)
        {
            throw new ValidationAppException("VALIDATION_ERROR", "One or more validation errors occurred.", errors);
        }

        return (name, mobile, request.BranchId, request.ProgramId, request.CourseIds!, decimal.Round(request.DiscountPercent, 2));
    }
}
