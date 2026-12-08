using Microsoft.AspNetCore.Mvc;
using StudentFeeLedger.Api.Application.Interfaces;
using StudentFeeLedger.Api.Contracts.Common;
using StudentFeeLedger.Api.Contracts.Students;

namespace StudentFeeLedger.Api.Controllers;

[ApiController]
[Route("students")]
public sealed class StudentsController : ControllerBase
{
    private readonly IAdmissionService _admissionService;

    public StudentsController(IAdmissionService admissionService)
    {
        _admissionService = admissionService;
    }

    [HttpPost]
    [ProducesResponseType(typeof(EnrollStudentResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Enroll(
        [FromBody] EnrollStudentRequest request,
        CancellationToken cancellationToken)
    {
        var enrolled = await _admissionService.EnrollAsync(request, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, enrolled);
    }
}
