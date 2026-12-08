using StudentFeeLedger.Api.Contracts.Setup;

namespace StudentFeeLedger.Api.Application.Interfaces;

public interface IBranchService
{
    Task<BranchResponse> CreateAsync(CreateBranchRequest request, CancellationToken cancellationToken);
    Task<IReadOnlyList<BranchResponse>> GetAllAsync(CancellationToken cancellationToken);
}

public interface IProgramService
{
    Task<ProgramResponse> CreateAsync(CreateProgramRequest request, CancellationToken cancellationToken);
    Task<IReadOnlyList<ProgramResponse>> GetAllAsync(CancellationToken cancellationToken);
    Task<CourseResponse> UpdateCourseFeeAsync(long courseId, UpdateCourseFeeRequest request, CancellationToken cancellationToken);
}
