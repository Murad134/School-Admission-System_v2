using System.Text.RegularExpressions;
using StudentFeeLedger.Api.Contracts.Setup;
using StudentFeeLedger.Api.Domain.Exceptions;

namespace StudentFeeLedger.Api.Validators;

public static partial class SetupValidators
{
    private const int MaxNameLength = 150;

    [GeneratedRegex("^[0-9]{2}$", RegexOptions.Compiled)]
    private static partial Regex TwoDigitCodeRegex();

    public static (string TrimmedName, string? ExplicitCode) ValidateCreateBranch(CreateBranchRequest request)
    {
        if (request is null)
        {
            throw new ValidationAppException("INVALID_INPUT", "Request body is required.");
        }

        var errors = new Dictionary<string, string[]>();

        var name = request.Name?.Trim() ?? string.Empty;
        if (string.IsNullOrEmpty(name))
        {
            errors["name"] = ["Branch name is required."];
        }
        else if (name.Length > MaxNameLength)
        {
            errors["name"] = [$"Branch name must not exceed {MaxNameLength} characters."];
        }

        string? code = null;
        if (request.Code is not null)
        {
            code = request.Code.Trim();
            if (!TwoDigitCodeRegex().IsMatch(code))
            {
                errors["code"] = ["Branch code must be exactly 2 numeric digits (00 to 99)."];
            }
        }

        if (errors.Count > 0)
        {
            throw new ValidationAppException("VALIDATION_ERROR", "One or more validation errors occurred.", errors);
        }

        return (name, code);
    }

    public static (string TrimmedName, IReadOnlyList<(string Name, long Fee)> Courses) ValidateCreateProgram(
        CreateProgramRequest request)
    {
        if (request is null)
        {
            throw new ValidationAppException("INVALID_INPUT", "Request body is required.");
        }

        var errors = new Dictionary<string, string[]>();

        var programName = request.Name?.Trim() ?? string.Empty;
        if (string.IsNullOrEmpty(programName))
        {
            errors["name"] = ["Program name is required."];
        }
        else if (programName.Length > MaxNameLength)
        {
            errors["name"] = [$"Program name must not exceed {MaxNameLength} characters."];
        }

        var validatedCourses = new List<(string Name, long Fee)>();
        if (request.Courses is null || request.Courses.Count == 0)
        {
            errors["courses"] = ["At least one course is required."];
        }
        else
        {
            var seenCourseNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (var i = 0; i < request.Courses.Count; i++)
            {
                var item = request.Courses[i];
                var courseName = item.Name?.Trim() ?? string.Empty;
                if (string.IsNullOrEmpty(courseName))
                {
                    errors[$"courses[{i}].name"] = ["Course name is required."];
                }
                else if (courseName.Length > MaxNameLength)
                {
                    errors[$"courses[{i}].name"] = [$"Course name must not exceed {MaxNameLength} characters."];
                }
                else if (!seenCourseNames.Add(courseName))
                {
                    errors[$"courses[{i}].name"] = [$"Duplicate course name '{courseName}' in program."];
                }

                if (item.Fee <= 0)
                {
                    errors[$"courses[{i}].fee"] = ["Course fee must be greater than zero."];
                }

                validatedCourses.Add((courseName, item.Fee));
            }
        }

        if (errors.Count > 0)
        {
            throw new ValidationAppException("VALIDATION_ERROR", "One or more validation errors occurred.", errors);
        }

        return (programName, validatedCourses);
    }

    public static long ValidateUpdateCourseFee(long courseId, UpdateCourseFeeRequest request)
    {
        if (request is null)
        {
            throw new ValidationAppException("INVALID_INPUT", "Request body is required.");
        }

        var errors = new Dictionary<string, string[]>();

        if (courseId <= 0)
        {
            errors["courseId"] = ["Course ID must be positive."];
        }

        if (request.Fee <= 0)
        {
            errors["fee"] = ["Course fee must be greater than zero."];
        }

        if (errors.Count > 0)
        {
            throw new ValidationAppException("VALIDATION_ERROR", "One or more validation errors occurred.", errors);
        }

        return request.Fee;
    }
}
