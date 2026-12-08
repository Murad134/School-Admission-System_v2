namespace StudentFeeLedger.Api.Contracts.Setup;

public sealed record CreateBranchRequest(
    string Name,
    string? Code = null);

public sealed record BranchResponse(
    long Id,
    string Code,
    string Name,
    DateTimeOffset CreatedAt);

public sealed record CreateProgramCourseRequest(
    string Name,
    long Fee);

public sealed record CreateProgramRequest(
    string Name,
    IReadOnlyList<CreateProgramCourseRequest> Courses);

public sealed record CourseResponse(
    long Id,
    long ProgramId,
    string Name,
    long Fee,
    DateTimeOffset UpdatedAt);

public sealed record ProgramResponse(
    long Id,
    string Name,
    DateTimeOffset CreatedAt,
    IReadOnlyList<CourseResponse> Courses);

public sealed record UpdateCourseFeeRequest(
    long Fee);
