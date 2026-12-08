using Microsoft.EntityFrameworkCore;
using Npgsql;
using StudentFeeLedger.Api.Application.Interfaces;
using StudentFeeLedger.Api.Contracts.Students;
using StudentFeeLedger.Api.Domain.Entities;
using StudentFeeLedger.Api.Domain.Exceptions;
using StudentFeeLedger.Api.Domain.Services;
using StudentFeeLedger.Api.Infrastructure.Persistence;
using StudentFeeLedger.Api.Validators;

namespace StudentFeeLedger.Api.Application.Services;

public sealed class AdmissionService : IAdmissionService
{
    private readonly AppDbContext _dbContext;
    private readonly ILogger<AdmissionService> _logger;

    public AdmissionService(AppDbContext dbContext, ILogger<AdmissionService> logger)
    {
        _dbContext = dbContext;
        _logger = logger;
    }

    public async Task<EnrollStudentResponse> EnrollAsync(
        EnrollStudentRequest request,
        CancellationToken cancellationToken)
    {
        var (name, mobile, branchId, programId, courseIds, discountPercent) =
            AdmissionValidators.ValidateEnroll(request);

        var isRelational = _dbContext.Database.IsRelational();
        await using var transaction = isRelational
            ? await _dbContext.Database.BeginTransactionAsync(cancellationToken)
            : null;

        try
        {
            var branch = await _dbContext.Branches
                .AsNoTracking()
                .SingleOrDefaultAsync(b => b.Id == branchId, cancellationToken);

            if (branch is null)
            {
                throw new NotFoundAppException(
                    "BRANCH_NOT_FOUND",
                    $"Branch {branchId} was not found.");
            }

            var program = await _dbContext.Programs
                .AsNoTracking()
                .SingleOrDefaultAsync(p => p.Id == programId, cancellationToken);

            if (program is null)
            {
                throw new NotFoundAppException(
                    "PROGRAM_NOT_FOUND",
                    $"Program {programId} was not found.");
            }

            var courses = await _dbContext.Courses
                .AsNoTracking()
                .Where(c => courseIds.Contains(c.Id))
                .ToListAsync(cancellationToken);

            if (courses.Count != courseIds.Count)
            {
                var foundIds = courses.Select(c => c.Id).ToHashSet();
                var missingIds = courseIds.Where(id => !foundIds.Contains(id)).ToList();
                throw new NotFoundAppException(
                    "COURSE_NOT_FOUND",
                    $"Course(s) {string.Join(", ", missingIds)} were not found.");
            }

            var foreignCourse = courses.FirstOrDefault(c => c.ProgramId != programId);
            if (foreignCourse is not null)
            {
                throw new ValidationAppException(
                    "VALIDATION_ERROR",
                    $"Course {foreignCourse.Id} ({foreignCourse.Name}) does not belong to program {program.Id}.",
                    new Dictionary<string, string[]>
                    {
                        ["courseIds"] = [$"Course '{foreignCourse.Name}' does not belong to the selected program."]
                    });
            }

            var mobileExists = await _dbContext.Students
                .AsNoTracking()
                .AnyAsync(s => s.MobileNumber == mobile, cancellationToken);

            if (mobileExists)
            {
                throw new ConflictAppException(
                    "DUPLICATE_MOBILE",
                    $"A student with mobile number '{mobile}' is already enrolled.");
            }

            var calculation = AdmissionFeeCalculator.Calculate(
                courses.Select(c => new CourseFeeInput(c.Id, c.Name, c.Fee)).ToList(),
                discountPercent);

            var now = DateTimeOffset.UtcNow;
            var student = new Student
            {
                Name = name,
                MobileNumber = mobile,
                CreatedAt = now,
                Enrollment = new Enrollment
                {
                    AdmissionBranchId = branch.Id,
                    ProgramId = program.Id,
                    ProgramNameSnapshot = program.Name,
                    TotalFee = calculation.TotalFee,
                    DiscountPercent = calculation.DiscountPercent,
                    TotalDiscount = calculation.TotalDiscount,
                    TotalPayable = calculation.TotalPayable,
                    EnrolledAt = now,
                    Courses = calculation.Courses.Select(c => new EnrollmentCourse
                    {
                        CourseId = c.CourseId,
                        CourseNameSnapshot = c.CourseName,
                        FeeSnapshot = c.Fee,
                        AllocatedDiscount = c.AllocatedDiscount,
                        PayableAmount = c.PayableAmount
                    }).ToList()
                }
            };

            _dbContext.Students.Add(student);
            await _dbContext.SaveChangesAsync(cancellationToken);

            if (transaction is not null)
            {
                await transaction.CommitAsync(cancellationToken);
            }

            _logger.LogInformation(
                "Enrolled student {StudentId} at branch {BranchCode} in program {ProgramId}: TotalFee={TotalFee}, Discount={TotalDiscount}, Payable={TotalPayable}.",
                student.Id,
                branch.Code,
                program.Id,
                calculation.TotalFee,
                calculation.TotalDiscount,
                calculation.TotalPayable);

            return new EnrollStudentResponse(
                Id: student.Id,
                Name: student.Name,
                MobileNumber: student.MobileNumber,
                BranchId: branch.Id,
                BranchCode: branch.Code,
                BranchName: branch.Name,
                ProgramId: program.Id,
                ProgramName: program.Name,
                TotalFee: calculation.TotalFee,
                DiscountPercent: calculation.DiscountPercent,
                TotalDiscount: calculation.TotalDiscount,
                TotalPayable: calculation.TotalPayable,
                TotalPaid: 0L,
                Due: calculation.TotalPayable,
                EnrolledAt: now,
                Courses: calculation.Courses
                    .Select(c => new EnrolledCourseBreakdownResponse(
                        c.CourseId,
                        c.CourseName,
                        c.Fee,
                        c.AllocatedDiscount,
                        c.PayableAmount))
                    .ToList());
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException pgEx &&
                                           pgEx.SqlState == PostgresErrorCodes.UniqueViolation)
        {
            _dbContext.ChangeTracker.Clear();
            throw new ConflictAppException(
                "DUPLICATE_MOBILE",
                $"A student with mobile number '{mobile}' is already enrolled.");
        }
    }
}
