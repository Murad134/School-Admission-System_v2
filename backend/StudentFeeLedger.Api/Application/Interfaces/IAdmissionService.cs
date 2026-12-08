using StudentFeeLedger.Api.Contracts.Students;

namespace StudentFeeLedger.Api.Application.Interfaces;

public interface IAdmissionService
{
    Task<EnrollStudentResponse> EnrollAsync(EnrollStudentRequest request, CancellationToken cancellationToken);
}
