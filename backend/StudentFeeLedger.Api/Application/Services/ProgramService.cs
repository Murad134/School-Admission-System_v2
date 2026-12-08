using Microsoft.EntityFrameworkCore;
using Npgsql;
using StudentFeeLedger.Api.Application.Interfaces;
using StudentFeeLedger.Api.Contracts.Setup;
using StudentFeeLedger.Api.Domain.Entities;
using StudentFeeLedger.Api.Domain.Exceptions;
using StudentFeeLedger.Api.Infrastructure.Persistence;
using StudentFeeLedger.Api.Validators;
using ProgramEntity = StudentFeeLedger.Api.Domain.Entities.Program;

namespace StudentFeeLedger.Api.Application.Services;

public sealed class ProgramService : IProgramService
{
    private readonly AppDbContext _dbContext;
    private readonly ILogger<ProgramService> _logger;

    public ProgramService(AppDbContext dbContext, ILogger<ProgramService> logger)
    {
        _dbContext = dbContext;
        _logger = logger;
    }

    public async Task<ProgramResponse> CreateAsync(
        CreateProgramRequest request,
        CancellationToken cancellationToken)
    {
        var (programName, courses) = SetupValidators.ValidateCreateProgram(request);

        var isRelational = _dbContext.Database.IsRelational();
        await using var transaction = isRelational
            ? await _dbContext.Database.BeginTransactionAsync(cancellationToken)
            : null;

        try
        {
            var normalizedName = programName.ToLower();
            var exists = await _dbContext.Programs
                .AsNoTracking()
                .AnyAsync(p => p.Name.ToLower() == normalizedName, cancellationToken);

            if (exists)
            {
                throw new ConflictAppException(
                    "DUPLICATE_PROGRAM",
                    $"Program '{programName}' already exists.");
            }

            var now = DateTimeOffset.UtcNow;
            var program = new ProgramEntity
            {
                Name = programName,
                CreatedAt = now,
                Courses = courses.Select(c => new Course
                {
                    Name = c.Name,
                    Fee = c.Fee,
                    UpdatedAt = now
                }).ToList()
            };

            _dbContext.Programs.Add(program);
            await _dbContext.SaveChangesAsync(cancellationToken);

            if (transaction is not null)
            {
                await transaction.CommitAsync(cancellationToken);
            }

            _logger.LogInformation(
                "Created program {ProgramId} ({ProgramName}) with {CourseCount} courses.",
                program.Id,
                program.Name,
                program.Courses.Count);

            return new ProgramResponse(
                program.Id,
                program.Name,
                program.CreatedAt,
                program.Courses
                    .OrderBy(c => c.Id)
                    .Select(c => new CourseResponse(c.Id, c.ProgramId, c.Name, c.Fee, c.UpdatedAt))
                    .ToList());
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException pgEx &&
                                           pgEx.SqlState == PostgresErrorCodes.UniqueViolation)
        {
            _dbContext.ChangeTracker.Clear();
            throw new ConflictAppException(
                "DUPLICATE_PROGRAM",
                $"Program '{programName}' or one of its courses already exists.");
        }
    }

    public async Task<IReadOnlyList<ProgramResponse>> GetAllAsync(CancellationToken cancellationToken)
    {
        var programs = await _dbContext.Programs
            .AsNoTracking()
            .Include(p => p.Courses)
            .OrderBy(p => p.Id)
            .ToListAsync(cancellationToken);

        return programs
            .Select(p => new ProgramResponse(
                p.Id,
                p.Name,
                p.CreatedAt,
                p.Courses
                    .OrderBy(c => c.Id)
                    .Select(c => new CourseResponse(c.Id, c.ProgramId, c.Name, c.Fee, c.UpdatedAt))
                    .ToList()))
            .ToList();
    }

    public async Task<CourseResponse> UpdateCourseFeeAsync(
        long courseId,
        UpdateCourseFeeRequest request,
        CancellationToken cancellationToken)
    {
        var newFee = SetupValidators.ValidateUpdateCourseFee(courseId, request);

        var course = await _dbContext.Courses
            .SingleOrDefaultAsync(c => c.Id == courseId, cancellationToken);

        if (course is null)
        {
            throw new NotFoundAppException(
                "COURSE_NOT_FOUND",
                $"Course {courseId} was not found.");
        }

        var oldFee = course.Fee;
        course.Fee = newFee;
        course.UpdatedAt = DateTimeOffset.UtcNow;

        await _dbContext.SaveChangesAsync(cancellationToken);

        _logger.LogInformation(
            "Updated course {CourseId} fee from {OldFee} to {NewFee} BDT (historical enrollment snapshots unchanged).",
            course.Id,
            oldFee,
            course.Fee);

        return new CourseResponse(course.Id, course.ProgramId, course.Name, course.Fee, course.UpdatedAt);
    }
}
