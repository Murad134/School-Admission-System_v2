using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using StudentFeeLedger.Api.Contracts.Common;
using StudentFeeLedger.Api.Contracts.Setup;
using StudentFeeLedger.Api.Contracts.Students;
using StudentFeeLedger.Api.Infrastructure.Persistence;
using Xunit;

namespace StudentFeeLedger.Tests.Integration;

public sealed class AdmissionEndpointTests : IClassFixture<PostgreSqlSchemaFixture>
{
    private readonly PostgreSqlSchemaFixture _fixture;

    public AdmissionEndpointTests(PostgreSqlSchemaFixture fixture)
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
    public async Task PostStudents_EnrollsAtomically_AndRollsBackOnFailure()
    {
        await using var factory = CreateFactory();
        using var client = factory.CreateClient();

        var branchRes = await client.PostAsJsonAsync("/branches", new CreateBranchRequest("Admission Branch " + Guid.NewGuid().ToString("N")[..6]));
        var branch = await branchRes.Content.ReadFromJsonAsync<BranchResponse>();
        Assert.NotNull(branch);

        var progRes = await client.PostAsJsonAsync("/programs", new CreateProgramRequest(
            "Admission Prog " + Guid.NewGuid().ToString("N")[..6],
            [
                new CreateProgramCourseRequest("Frontend", 3500),
                new CreateProgramCourseRequest("Backend", 3500),
                new CreateProgramCourseRequest("Database", 1750)
            ]));
        var program = await progRes.Content.ReadFromJsonAsync<ProgramResponse>();
        Assert.NotNull(program);

        // 1. Valid enrollment with half-Taka discount (8750 * 1% = 87.5 -> 88)
        var mobile = "017" + Random.Shared.Next(10000000, 99999999);
        var enrollRes = await client.PostAsJsonAsync("/students", new EnrollStudentRequest(
            "Karim Ahmed",
            mobile,
            branch.Id,
            program.Id,
            program.Courses.Select(c => c.Id).ToList(),
            1.0m));

        Assert.Equal(HttpStatusCode.Created, enrollRes.StatusCode);
        var enrolled = await enrollRes.Content.ReadFromJsonAsync<EnrollStudentResponse>();
        Assert.NotNull(enrolled);
        Assert.Equal(8750L, enrolled.TotalFee);
        Assert.Equal(88L, enrolled.TotalDiscount);
        Assert.Equal(8662L, enrolled.TotalPayable);

        // 2. Duplicate mobile fails with 409 and rolls back atomically (no duplicate student row)
        var countBefore = await CountStudentsAsync();
        var dupRes = await client.PostAsJsonAsync("/students", new EnrollStudentRequest(
            "Another Name",
            mobile,
            branch.Id,
            program.Id,
            [program.Courses[0].Id],
            0m));
        Assert.Equal(HttpStatusCode.Conflict, dupRes.StatusCode);
        var dupErr = await dupRes.Content.ReadFromJsonAsync<ApiErrorResponse>();
        Assert.Equal("DUPLICATE_MOBILE", dupErr?.Error.Code);

        var countAfter = await CountStudentsAsync();
        Assert.Equal(countBefore, countAfter);

        // 3. Invalid branch fails without creating an orphan student
        var badBranchRes = await client.PostAsJsonAsync("/students", new EnrollStudentRequest(
            "Orphan Check",
            "019" + Random.Shared.Next(10000000, 99999999),
            999999,
            program.Id,
            [program.Courses[0].Id],
            0m));
        Assert.Equal(HttpStatusCode.NotFound, badBranchRes.StatusCode);
        Assert.Equal(countBefore, await CountStudentsAsync());
    }

    private async Task<int> CountStudentsAsync()
    {
        await using var db = _fixture.CreateContext();
        return await db.Students.CountAsync();
    }
}
