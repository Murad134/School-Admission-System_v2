using Microsoft.AspNetCore.Mvc;
using StudentFeeLedger.Api.Application.Interfaces;
using StudentFeeLedger.Api.Contracts.Common;
using StudentFeeLedger.Api.Contracts.Setup;

namespace StudentFeeLedger.Api.Controllers;

[ApiController]
[Route("programs")]
public sealed class ProgramsController : ControllerBase
{
    private readonly IProgramService _programService;

    public ProgramsController(IProgramService programService)
    {
        _programService = programService;
    }

    [HttpPost]
    [ProducesResponseType(typeof(ProgramResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiErrorResponse), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Create(
        [FromBody] CreateProgramRequest request,
        CancellationToken cancellationToken)
    {
        var created = await _programService.CreateAsync(request, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, created);
    }

    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<ProgramResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAll(CancellationToken cancellationToken)
    {
        var programs = await _programService.GetAllAsync(cancellationToken);
        return Ok(programs);
    }
}
