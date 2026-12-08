using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using StudentFeeLedger.Api.Application.Services;
using StudentFeeLedger.Api.Contracts.Setup;
using StudentFeeLedger.Api.Contracts.Students;
using StudentFeeLedger.Api.Domain.Entities;
using StudentFeeLedger.Api.Domain.Exceptions;
using StudentFeeLedger.Api.Infrastructure.Persistence;
using Xunit;
using ProgramEntity = StudentFeeLedger.Api.Domain.Entities.Program;

namespace StudentFeeLedger.Tests.Unit;

public sealed class AdmissionServiceTests
{
    private static AppDbContext CreateInMemoryDb()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options;

        return new AppDbContext(options);
    }

    private static async Task<(Branch Branch, ProgramEntity Program1, ProgramEntity Program2)> SeedCatalogAsync(AppDbContext db)
    {
        var now = DateTimeOffset.UtcNow;
        var branch = new Branch
        {
            Code = "01",
            Name = "Dhaka Main",
            CreatedAt = now,
            ReceiptCounter = new BranchReceiptCounter { LastNumber = 0 }
        };
        var p1 = new ProgramEntity
        {
            Name = "Web Development",
            CreatedAt = now,
            Courses =
            [
                new Course { Name = "Frontend", Fee = 12000, UpdatedAt = now },
                new Course { Name = "Backend", Fee = 15000, UpdatedAt = now },
                new Course { Name = "Database", Fee = 8000, UpdatedAt = now }
            ]
        };
        var p2 = new ProgramEntity
        {
            Name = "Mobile Dev",
            CreatedAt = now,
            Courses =
            [
                new Course { Name = "Flutter", Fee = 14000, UpdatedAt = now }
            ]
        };

        db.Branches.Add(branch);
        db.Programs.AddRange(p1, p2);
        await db.SaveChangesAsync();
        return (branch, p1, p2);
    }

    [Fact]
    public async Task Enroll_ValidRequest_SavesStudentEnrollmentAndSnapshots()
    {
        await using var db = CreateInMemoryDb();
        var (branch, p1, _) = await SeedCatalogAsync(db);
        var selectedCourses = p1.Courses.Take(2).ToList();

        var service = new AdmissionService(db, NullLogger<AdmissionService>.Instance);
        var result = await service.EnrollAsync(new EnrollStudentRequest(
            "Rahim Uddin",
            "01711000001",
            branch.Id,
            p1.Id,
            selectedCourses.Select(c => c.Id).ToList(),
            15.0m),
            CancellationToken.None);

        Assert.Equal("Rahim Uddin", result.Name);
        Assert.Equal(branch.Id, result.BranchId);
        Assert.Equal("01", result.BranchCode);
        Assert.Equal(27000L, result.TotalFee);
        Assert.Equal(4050L, result.TotalDiscount);
        Assert.Equal(22950L, result.TotalPayable);
        Assert.Equal(0L, result.TotalPaid);
        Assert.Equal(22950L, result.Due);
        Assert.Equal(2, result.Courses.Count);
        Assert.Equal(4050L, result.Courses.Sum(c => c.Discount));
        Assert.Equal(22950L, result.Courses.Sum(c => c.Payable));
    }

    [Fact]
    public async Task Enroll_CourseFeeChangedAfterAdmission_DoesNotModifySnapshots()
    {
        await using var db = CreateInMemoryDb();
        var (branch, p1, _) = await SeedCatalogAsync(db);
        var frontend = p1.Courses.Single(c => c.Name == "Frontend");

        var admissionService = new AdmissionService(db, NullLogger<AdmissionService>.Instance);
        var enrolled = await admissionService.EnrollAsync(new EnrollStudentRequest(
            "Snapshot Student",
            "01711000002",
            branch.Id,
            p1.Id,
            [frontend.Id],
            10m),
            CancellationToken.None);

        var programService = new ProgramService(db, NullLogger<ProgramService>.Instance);
        await programService.UpdateCourseFeeAsync(frontend.Id, new UpdateCourseFeeRequest(25000), CancellationToken.None);

        var enrollment = await db.Enrollments
            .Include(e => e.Courses)
            .SingleAsync(e => e.StudentId == enrolled.Id);

        Assert.Equal(12000L, enrollment.TotalFee);
        Assert.Equal(1200L, enrollment.TotalDiscount);
        Assert.Equal(10800L, enrollment.TotalPayable);
        var courseSnap = Assert.Single(enrollment.Courses);
        Assert.Equal(12000L, courseSnap.FeeSnapshot);
        Assert.Equal(1200L, courseSnap.AllocatedDiscount);
        Assert.Equal(10800L, courseSnap.PayableAmount);
    }

    [Fact]
    public async Task Enroll_InvalidProgramOrBranch_Throws404NotFound()
    {
        await using var db = CreateInMemoryDb();
        var (branch, p1, _) = await SeedCatalogAsync(db);
        var courseId = p1.Courses.First().Id;
        var service = new AdmissionService(db, NullLogger<AdmissionService>.Instance);

        var missingBranch = await Assert.ThrowsAsync<NotFoundAppException>(() =>
            service.EnrollAsync(new EnrollStudentRequest("A", "01700000001", 9999, p1.Id, [courseId], 0m), CancellationToken.None));
        Assert.Equal("BRANCH_NOT_FOUND", missingBranch.ErrorCode);

        var missingProgram = await Assert.ThrowsAsync<NotFoundAppException>(() =>
            service.EnrollAsync(new EnrollStudentRequest("A", "01700000002", branch.Id, 9999, [courseId], 0m), CancellationToken.None));
        Assert.Equal("PROGRAM_NOT_FOUND", missingProgram.ErrorCode);
    }

    [Fact]
    public async Task Enroll_EmptyOrDuplicateOrForeignCourse_Throws400Validation()
    {
        await using var db = CreateInMemoryDb();
        var (branch, p1, p2) = await SeedCatalogAsync(db);
        var c1 = p1.Courses.First().Id;
        var foreignCourse = p2.Courses.Single().Id;
        var service = new AdmissionService(db, NullLogger<AdmissionService>.Instance);

        await Assert.ThrowsAsync<ValidationAppException>(() =>
            service.EnrollAsync(new EnrollStudentRequest("A", "01700000003", branch.Id, p1.Id, [], 0m), CancellationToken.None));

        await Assert.ThrowsAsync<ValidationAppException>(() =>
            service.EnrollAsync(new EnrollStudentRequest("A", "01700000004", branch.Id, p1.Id, [c1, c1], 0m), CancellationToken.None));

        await Assert.ThrowsAsync<ValidationAppException>(() =>
            service.EnrollAsync(new EnrollStudentRequest("A", "01700000005", branch.Id, p1.Id, [c1, foreignCourse], 0m), CancellationToken.None));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(100.01)]
    [InlineData(10.125)]
    public async Task Enroll_InvalidDiscountPercent_Throws400Validation(decimal discount)
    {
        await using var db = CreateInMemoryDb();
        var (branch, p1, _) = await SeedCatalogAsync(db);
        var c1 = p1.Courses.First().Id;
        var service = new AdmissionService(db, NullLogger<AdmissionService>.Instance);

        await Assert.ThrowsAsync<ValidationAppException>(() =>
            service.EnrollAsync(new EnrollStudentRequest("A", "01700000006", branch.Id, p1.Id, [c1], discount), CancellationToken.None));
    }
}
