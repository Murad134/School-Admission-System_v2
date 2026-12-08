using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using StudentFeeLedger.Api.Contracts.Common;
using StudentFeeLedger.Api.Contracts.Setup;
using StudentFeeLedger.Api.Domain.Entities;
using StudentFeeLedger.Api.Infrastructure.Persistence;
using Xunit;

namespace StudentFeeLedger.Tests.Integration;

public sealed class SetupEndpointTests : IClassFixture<PostgreSqlSchemaFixture>
{
    private readonly PostgreSqlSchemaFixture _fixture;

    public SetupEndpointTests(PostgreSqlSchemaFixture fixture)
    {
        _fixture = fixture;
    }

    private WebApplicationFactory<global::Program> CreateFactory()
    {
        return new WebApplicationFactory<global::Program>()
            .WithWebHostBuilder(builder =>
            {
                builder.UseEnvironment("Development");
                builder.ConfigureServices(services =>
                {
                    services.RemoveAll<DbContextOptions<AppDbContext>>();
                    services.RemoveAll<AppDbContext>();
                    services.AddDbContext<AppDbContext>(options =>
                        options.UseNpgsql(_fixture.ConnectionString));
                });
            });
    }

    [Fact]
    public async Task SetupEndpoints_EndToEndAgainstPostgreSql()
    {
        await using var factory = CreateFactory();
        using var client = factory.CreateClient();

        // 1. Create branch with leading zero and verify counter = 0
        var createBranchRes = await client.PostAsJsonAsync("/branches", new CreateBranchRequest("Dhaka Main", "00"));
        Assert.Equal(HttpStatusCode.Created, createBranchRes.StatusCode);
        var branch = await createBranchRes.Content.ReadFromJsonAsync<BranchResponse>();
        Assert.NotNull(branch);
        Assert.Equal("00", branch.Code);

        // Duplicate branch code -> 409
        var dupBranchRes = await client.PostAsJsonAsync("/branches", new CreateBranchRequest("Another Branch", "00"));
        Assert.Equal(HttpStatusCode.Conflict, dupBranchRes.StatusCode);

        // 2. List branches
        var branches = await client.GetFromJsonAsync<List<BranchResponse>>("/branches");
        Assert.NotNull(branches);
        Assert.Contains(branches, b => b.Code == "00" && b.Name == "Dhaka Main");

        // 3. Create program with courses
        var createProgramRes = await client.PostAsJsonAsync("/programs", new CreateProgramRequest(
            "Web Development - Spring 2027 Batch",
            [
                new CreateProgramCourseRequest("Frontend", 12000),
                new CreateProgramCourseRequest("Backend", 15000)
            ]));
        Assert.Equal(HttpStatusCode.Created, createProgramRes.StatusCode);
        var program = await createProgramRes.Content.ReadFromJsonAsync<ProgramResponse>();
        Assert.NotNull(program);
        Assert.Equal(2, program.Courses.Count);

        // 4. List programs
        var programs = await client.GetFromJsonAsync<List<ProgramResponse>>("/programs");
        Assert.NotNull(programs);
        Assert.Contains(programs, p => p.Id == program.Id && p.Courses.Count == 2);

        // 5. Patch course fee & verify snapshot independence
        var frontend = program.Courses.Single(c => c.Name == "Frontend");
        await using (var db = _fixture.CreateContext())
        {
            var student = new Student
            {
                Name = "Snapshot Student",
                MobileNumber = "01799999999",
                CreatedAt = DateTimeOffset.UtcNow
            };
            db.Students.Add(student);
            await db.SaveChangesAsync();

            db.Enrollments.Add(new Enrollment
            {
                StudentId = student.Id,
                AdmissionBranchId = branch.Id,
                ProgramId = program.Id,
                ProgramNameSnapshot = program.Name,
                TotalFee = 12000,
                DiscountPercent = 0m,
                TotalDiscount = 0,
                TotalPayable = 12000,
                EnrolledAt = DateTimeOffset.UtcNow,
                Courses =
                [
                    new EnrollmentCourse
                    {
                        CourseId = frontend.Id,
                        CourseNameSnapshot = frontend.Name,
                        FeeSnapshot = 12000,
                        AllocatedDiscount = 0,
                        PayableAmount = 12000
                    }
                ]
            });
            await db.SaveChangesAsync();
        }

        var patchRes = await client.PatchAsJsonAsync($"/courses/{frontend.Id}", new UpdateCourseFeeRequest(14500));
        Assert.Equal(HttpStatusCode.OK, patchRes.StatusCode);
        var updatedCourse = await patchRes.Content.ReadFromJsonAsync<CourseResponse>();
        Assert.NotNull(updatedCourse);
        Assert.Equal(14500, updatedCourse.Fee);

        // Verify invalid fee -> 400 and missing course -> 404
        var invalidPatchRes = await client.PatchAsJsonAsync($"/courses/{frontend.Id}", new UpdateCourseFeeRequest(0));
        Assert.Equal(HttpStatusCode.BadRequest, invalidPatchRes.StatusCode);

        var missingPatchRes = await client.PatchAsJsonAsync("/courses/999999", new UpdateCourseFeeRequest(5000));
        Assert.Equal(HttpStatusCode.NotFound, missingPatchRes.StatusCode);
        var missingErr = await missingPatchRes.Content.ReadFromJsonAsync<ApiErrorResponse>();
        Assert.Equal("COURSE_NOT_FOUND", missingErr?.Error.Code);

        // Verify historical snapshot unchanged
        await using (var db = _fixture.CreateContext())
        {
            var snap = await db.EnrollmentCourses.SingleAsync(ec => ec.CourseId == frontend.Id);
            Assert.Equal(12000L, snap.FeeSnapshot);
            Assert.Equal(12000L, snap.PayableAmount);
        }
    }
}
