using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using StudentFeeLedger.Api.Application.Services;
using StudentFeeLedger.Api.Contracts.Setup;
using StudentFeeLedger.Api.Domain.Entities;
using StudentFeeLedger.Api.Domain.Exceptions;
using StudentFeeLedger.Api.Infrastructure.Persistence;
using Xunit;
using ProgramEntity = StudentFeeLedger.Api.Domain.Entities.Program;

namespace StudentFeeLedger.Tests.Unit;

public sealed class SetupServiceTests
{
    private static AppDbContext CreateInMemoryDb()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options;

        return new AppDbContext(options);
    }

    [Fact]
    public async Task CreateBranch_AutoAssignsLeadingZeroCode_AndInitializesCounterToZero()
    {
        await using var db = CreateInMemoryDb();
        var service = new BranchService(db, NullLogger<BranchService>.Instance);

        var first = await service.CreateAsync(new CreateBranchRequest("Dhaka Main Branch"), CancellationToken.None);
        var second = await service.CreateAsync(new CreateBranchRequest("Chattogram Branch"), CancellationToken.None);

        Assert.Equal("00", first.Code);
        Assert.Equal("01", second.Code);

        var counter1 = await db.BranchReceiptCounters.SingleAsync(c => c.BranchId == first.Id);
        var counter2 = await db.BranchReceiptCounters.SingleAsync(c => c.BranchId == second.Id);
        Assert.Equal(0L, counter1.LastNumber);
        Assert.Equal(0L, counter2.LastNumber);
    }

    [Fact]
    public async Task CreateBranch_ExplicitLeadingZeroCode_Preserved()
    {
        await using var db = CreateInMemoryDb();
        var service = new BranchService(db, NullLogger<BranchService>.Instance);

        var created = await service.CreateAsync(new CreateBranchRequest("Sylhet Branch", "07"), CancellationToken.None);

        Assert.Equal("07", created.Code);
        var reloaded = await db.Branches.SingleAsync(b => b.Id == created.Id);
        Assert.Equal("07", reloaded.Code);
    }

    [Fact]
    public async Task CreateBranch_DuplicateCode_Throws409Conflict()
    {
        await using var db = CreateInMemoryDb();
        var service = new BranchService(db, NullLogger<BranchService>.Instance);

        await service.CreateAsync(new CreateBranchRequest("Dhaka Main", "01"), CancellationToken.None);

        var ex = await Assert.ThrowsAsync<ConflictAppException>(() =>
            service.CreateAsync(new CreateBranchRequest("Mirpur Branch", "01"), CancellationToken.None));

        Assert.Equal("DUPLICATE_BRANCH", ex.ErrorCode);
    }

    [Theory]
    [InlineData("")]
    [InlineData("1")]
    [InlineData("123")]
    [InlineData("AB")]
    public async Task CreateBranch_InvalidCodeFormat_Throws400Validation(string invalidCode)
    {
        await using var db = CreateInMemoryDb();
        var service = new BranchService(db, NullLogger<BranchService>.Instance);

        await Assert.ThrowsAsync<ValidationAppException>(() =>
            service.CreateAsync(new CreateBranchRequest("Test Branch", invalidCode), CancellationToken.None));
    }

    [Fact]
    public async Task CreateBranch_Exceeding100BranchCodes_Throws422()
    {
        await using var db = CreateInMemoryDb();
        var now = DateTimeOffset.UtcNow;
        for (var i = 0; i < 100; i++)
        {
            db.Branches.Add(new Branch
            {
                Code = i.ToString("D2"),
                Name = $"Branch {i:D2}",
                CreatedAt = now,
                ReceiptCounter = new BranchReceiptCounter { LastNumber = 0 }
            });
        }
        await db.SaveChangesAsync();

        var service = new BranchService(db, NullLogger<BranchService>.Instance);

        var ex = await Assert.ThrowsAsync<UnprocessableAppException>(() =>
            service.CreateAsync(new CreateBranchRequest("Branch 101"), CancellationToken.None));

        Assert.Equal("BRANCH_CODE_CAPACITY_EXHAUSTED", ex.ErrorCode);
    }

    [Fact]
    public async Task GetAllBranches_ReturnsBranchesOrderedByCode()
    {
        await using var db = CreateInMemoryDb();
        var service = new BranchService(db, NullLogger<BranchService>.Instance);

        await service.CreateAsync(new CreateBranchRequest("Branch B", "05"), CancellationToken.None);
        await service.CreateAsync(new CreateBranchRequest("Branch A", "00"), CancellationToken.None);

        var list = await service.GetAllAsync(CancellationToken.None);

        Assert.Equal(2, list.Count);
        Assert.Equal(["00", "05"], list.Select(x => x.Code).ToArray());
    }

    [Fact]
    public async Task CreateAndListPrograms_PersistsCoursesAndCurrentFees()
    {
        await using var db = CreateInMemoryDb();
        var service = new ProgramService(db, NullLogger<ProgramService>.Instance);

        var created = await service.CreateAsync(new CreateProgramRequest(
            "Web Development - Spring 2027 Batch",
            [
                new CreateProgramCourseRequest("Frontend", 12000),
                new CreateProgramCourseRequest("Backend", 15000),
                new CreateProgramCourseRequest("Database", 8000)
            ]),
            CancellationToken.None);

        Assert.Equal("Web Development - Spring 2027 Batch", created.Name);
        Assert.Equal(3, created.Courses.Count);

        var programs = await service.GetAllAsync(CancellationToken.None);
        var loaded = Assert.Single(programs);
        Assert.Equal(3, loaded.Courses.Count);
        Assert.Contains(loaded.Courses, c => c.Name == "Frontend" && c.Fee == 12000);
        Assert.Contains(loaded.Courses, c => c.Name == "Backend" && c.Fee == 15000);
        Assert.Contains(loaded.Courses, c => c.Name == "Database" && c.Fee == 8000);
    }

    [Fact]
    public async Task CreateProgram_InvalidCoursesOrFees_Throws400Validation()
    {
        await using var db = CreateInMemoryDb();
        var service = new ProgramService(db, NullLogger<ProgramService>.Instance);

        await Assert.ThrowsAsync<ValidationAppException>(() =>
            service.CreateAsync(new CreateProgramRequest("Empty Program", []), CancellationToken.None));

        await Assert.ThrowsAsync<ValidationAppException>(() =>
            service.CreateAsync(new CreateProgramRequest("Zero Fee", [new CreateProgramCourseRequest("A", 0)]), CancellationToken.None));

        await Assert.ThrowsAsync<ValidationAppException>(() =>
            service.CreateAsync(new CreateProgramRequest("Duplicate Courses", [
                new CreateProgramCourseRequest("Frontend", 1000),
                new CreateProgramCourseRequest("frontend", 2000)
            ]), CancellationToken.None));
    }

    [Fact]
    public async Task UpdateCourseFee_UpdatesCurrentFee_AndLeavesEnrollmentSnapshotUnchanged()
    {
        await using var db = CreateInMemoryDb();
        var now = DateTimeOffset.UtcNow;

        var branch = new Branch
        {
            Code = "01",
            Name = "Main Branch",
            CreatedAt = now,
            ReceiptCounter = new BranchReceiptCounter { LastNumber = 0 }
        };
        var program = new ProgramEntity
        {
            Name = "Web Dev",
            CreatedAt = now,
            Courses =
            [
                new Course { Name = "Frontend", Fee = 12000, UpdatedAt = now }
            ]
        };
        db.Branches.Add(branch);
        db.Programs.Add(program);
        await db.SaveChangesAsync();

        var course = program.Courses.Single();
        var student = new Student
        {
            Name = "Rahim",
            MobileNumber = "01711000001",
            CreatedAt = now
        };
        db.Students.Add(student);
        await db.SaveChangesAsync();

        var enrollment = new Enrollment
        {
            StudentId = student.Id,
            AdmissionBranchId = branch.Id,
            ProgramId = program.Id,
            ProgramNameSnapshot = program.Name,
            TotalFee = 12000,
            DiscountPercent = 10m,
            TotalDiscount = 1200,
            TotalPayable = 10800,
            EnrolledAt = now,
            Courses =
            [
                new EnrollmentCourse
                {
                    CourseId = course.Id,
                    CourseNameSnapshot = course.Name,
                    FeeSnapshot = 12000,
                    AllocatedDiscount = 1200,
                    PayableAmount = 10800
                }
            ]
        };
        db.Enrollments.Add(enrollment);
        await db.SaveChangesAsync();

        var service = new ProgramService(db, NullLogger<ProgramService>.Instance);
        var updated = await service.UpdateCourseFeeAsync(course.Id, new UpdateCourseFeeRequest(18000), CancellationToken.None);

        Assert.Equal(18000, updated.Fee);

        var reloadedEnrollment = await db.Enrollments
            .Include(e => e.Courses)
            .SingleAsync(e => e.Id == enrollment.Id);

        Assert.Equal(12000L, reloadedEnrollment.TotalFee);
        Assert.Equal(10800L, reloadedEnrollment.TotalPayable);
        var snap = Assert.Single(reloadedEnrollment.Courses);
        Assert.Equal(12000L, snap.FeeSnapshot);
        Assert.Equal(1200L, snap.AllocatedDiscount);
        Assert.Equal(10800L, snap.PayableAmount);
    }

    [Theory]
    [InlineData(0L)]
    [InlineData(-100L)]
    public async Task UpdateCourseFee_InvalidFee_Throws400Validation(long invalidFee)
    {
        await using var db = CreateInMemoryDb();
        var service = new ProgramService(db, NullLogger<ProgramService>.Instance);

        await Assert.ThrowsAsync<ValidationAppException>(() =>
            service.UpdateCourseFeeAsync(1, new UpdateCourseFeeRequest(invalidFee), CancellationToken.None));
    }

    [Fact]
    public async Task UpdateCourseFee_MissingCourse_Throws404NotFound()
    {
        await using var db = CreateInMemoryDb();
        var service = new ProgramService(db, NullLogger<ProgramService>.Instance);

        var ex = await Assert.ThrowsAsync<NotFoundAppException>(() =>
            service.UpdateCourseFeeAsync(9999, new UpdateCourseFeeRequest(5000), CancellationToken.None));

        Assert.Equal("COURSE_NOT_FOUND", ex.ErrorCode);
    }
}
