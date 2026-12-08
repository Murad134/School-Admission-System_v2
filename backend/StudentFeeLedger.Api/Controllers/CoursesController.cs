using Microsoft.AspNetCore.Mvc;
using StudentFeeLedger.Api.Application.Interfaces;
using StudentFeeLedger.Api.Contracts.Common;
using StudentFeeLedger.Api.Contracts.Setup;

namespace StudentFeeLedger.Api.Controllers;

[ApiController]
[Route("courses")]
public sealed class CoursesController : ControllerBase
{
    private readonly IProgramService _programService;

    public CoursesController(IProgramService programService)
    {
        _programService = programService;
    }

    [HttpPatch("{courseId:long}")]
    [ProducesResponseType(typeof(CourseResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdateFee(
        long courseId,
        [FromBody] UpdateCourseFeeRequest request,
        CancellationToken cancellationToken)
    {
        var updated = await _programService.UpdateCourseFeeAsync(courseId, request, cancellationToken);
        return Ok(updated);
    }
}
