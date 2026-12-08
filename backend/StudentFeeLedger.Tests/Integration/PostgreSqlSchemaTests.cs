using Microsoft.EntityFrameworkCore;
using Npgsql;
using StudentFeeLedger.Api.Configuration;
using StudentFeeLedger.Api.Domain.Entities;
using StudentFeeLedger.Api.Infrastructure.Persistence;
using Xunit;
using ProgramEntity = StudentFeeLedger.Api.Domain.Entities.Program;

namespace StudentFeeLedger.Tests.Integration;

public sealed class PostgreSqlSchemaFixture : IAsyncLifetime
{
    private string _adminConnectionString = string.Empty;
    private string _testDatabaseName = string.Empty;

    public string ConnectionString { get; private set; } = string.Empty;

    public async Task InitializeAsync()
    {
        DotEnvLoader.LoadIfPresent(Directory.GetCurrentDirectory());

        var baseConnectionString =
            Environment.GetEnvironmentVariable("TEST_POSTGRES_CONNECTION_STRING")
            ?? Environment.GetEnvironmentVariable("POSTGRES_CONNECTION_STRING")
            ?? "Host=localhost;Port=5432;Database=student_fee_ledger;Username=postgres;Password=postgres";

        var builder = new NpgsqlConnectionStringBuilder(baseConnectionString);
        _testDatabaseName = $"sfl_schema_test_{Guid.NewGuid():N}";

        var adminBuilder = new NpgsqlConnectionStringBuilder(baseConnectionString)
        {
            Database = "postgres"
        };
        _adminConnectionString = adminBuilder.ConnectionString;

        await using (var conn = new NpgsqlConnection(_adminConnectionString))
        {
            await conn.OpenAsync();
            await using var cmd = conn.CreateCommand();
            cmd.CommandText = $"CREATE DATABASE \"{_testDatabaseName}\";";
            await cmd.ExecuteNonQueryAsync();
        }

        builder.Database = _testDatabaseName;
        ConnectionString = builder.ConnectionString;

        await using var db = CreateContext();
        await db.Database.MigrateAsync();
    }

    public AppDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql(ConnectionString)
            .Options;

        return new AppDbContext(options);
    }

    public async Task DisposeAsync()
    {
        if (string.IsNullOrWhiteSpace(_adminConnectionString) || string.IsNullOrWhiteSpace(_testDatabaseName))
        {
            return;
        }

        NpgsqlConnection.ClearAllPools();

        try
        {
            await using var conn = new NpgsqlConnection(_adminConnectionString);
            await conn.OpenAsync();
            await using var cmd = conn.CreateCommand();
            cmd.CommandText = $"""
                SELECT pg_terminate_backend(pid)
                FROM pg_stat_activity
                WHERE datname = '{_testDatabaseName}' AND pid <> pg_backend_pid();
                DROP DATABASE IF EXISTS "{_testDatabaseName}";
                """;
            await cmd.ExecuteNonQueryAsync();
        }
        catch
        {
            // Best-effort cleanup of ephemeral test database
        }
    }
}

public sealed class PostgreSqlSchemaTests : IClassFixture<PostgreSqlSchemaFixture>
{
    private readonly PostgreSqlSchemaFixture _fixture;

    public PostgreSqlSchemaTests(PostgreSqlSchemaFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task Migration_CreatesExpectedTablesColumnTypesAndNoCounterSequence()
    {
        await using var conn = new NpgsqlConnection(_fixture.ConnectionString);
        await conn.OpenAsync();

        var tables = new HashSet<string>();
        await using (var cmd = conn.CreateCommand())
        {
            cmd.CommandText = """
                SELECT table_name
                FROM information_schema.tables
                WHERE table_schema = 'public' AND table_type = 'BASE TABLE';
                """;
            await using var reader = await cmd.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                tables.Add(reader.GetString(0));
            }
        }

        string[] expectedTables =
        [
            "branches",
            "branch_receipt_counters",
            "programs",
            "courses",
            "students",
            "enrollments",
            "enrollment_courses",
            "payments",
            "payment_reversals",
            "idempotency_records"
        ];

        foreach (var table in expectedTables)
        {
            Assert.Contains(table, tables);
        }

        // Verify key column types
        await using (var cmd = conn.CreateCommand())
        {
            cmd.CommandText = """
                SELECT table_name, column_name, data_type, character_maximum_length, numeric_precision, numeric_scale
                FROM information_schema.columns
                WHERE table_schema = 'public'
                  AND ((table_name = 'branches' AND column_name = 'code')
                    OR (table_name = 'payments' AND column_name IN ('receipt_number', 'amount', 'received_at'))
                    OR (table_name = 'enrollments' AND column_name IN ('discount_percent', 'total_payable')));
                """;
            await using var reader = await cmd.ExecuteReaderAsync();
            var cols = new Dictionary<string, (string Type, int? MaxLen, int? Prec, int? Scale)>();
            while (await reader.ReadAsync())
            {
                var key = $"{reader.GetString(0)}.{reader.GetString(1)}";
                cols[key] = (
                    reader.GetString(2),
                    reader.IsDBNull(3) ? null : reader.GetInt32(3),
                    reader.IsDBNull(4) ? null : reader.GetInt32(4),
                    reader.IsDBNull(5) ? null : reader.GetInt32(5));
            }

            Assert.Equal(("character varying", 2, null, null), cols["branches.code"]);
            Assert.Equal(("character varying", 10, null, null), cols["payments.receipt_number"]);
            Assert.Equal("bigint", cols["payments.amount"].Type);
            Assert.Equal("timestamp with time zone", cols["payments.received_at"].Type);
            Assert.Equal(("numeric", null, 5, 2), cols["enrollments.discount_percent"]);
            Assert.Equal("bigint", cols["enrollments.total_payable"].Type);
        }

        // Verify NO sequence exists for branch_receipt_counters
        await using (var cmd = conn.CreateCommand())
        {
            cmd.CommandText = """
                SELECT pg_get_serial_sequence('branch_receipt_counters', 'last_number'),
                       pg_get_serial_sequence('branch_receipt_counters', 'branch_id');
                """;
            await using var reader = await cmd.ExecuteReaderAsync();
            Assert.True(await reader.ReadAsync());
            Assert.True(reader.IsDBNull(0));
            Assert.True(reader.IsDBNull(1));
        }
    }

    [Fact]
    public async Task UniqueBranchCode_AndCounterInitialization_EnforcedByPostgreSql()
    {
        await using var db = _fixture.CreateContext();
        var now = DateTimeOffset.UtcNow;

        var branch1 = new Branch
        {
            Code = "01",
            Name = "Branch One " + Guid.NewGuid().ToString("N")[..6],
            CreatedAt = now,
            ReceiptCounter = new BranchReceiptCounter()
        };
        db.Branches.Add(branch1);
        await db.SaveChangesAsync();

        var loadedCounter = await db.BranchReceiptCounters.SingleAsync(c => c.BranchId == branch1.Id);
        Assert.Equal(0L, loadedCounter.LastNumber);

        var branchDuplicateCode = new Branch
        {
            Code = "01",
            Name = "Branch Duplicate Code " + Guid.NewGuid().ToString("N")[..6],
            CreatedAt = now,
            ReceiptCounter = new BranchReceiptCounter()
        };
        db.Branches.Add(branchDuplicateCode);

        var ex = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        var pgEx = Assert.IsType<PostgresException>(ex.InnerException);
        Assert.Equal(PostgresErrorCodes.UniqueViolation, pgEx.SqlState);
    }

    [Fact]
    public async Task ReceiptNumber_PreservesLeadingZeros_AndEnforcesUniqueness()
    {
        await using var db = _fixture.CreateContext();
        var seed = await SeedEnrolledStudentAsync(db, branchCode: "00");

        var payment1 = new Payment
        {
            StudentId = seed.Student.Id,
            EnrollmentId = seed.Enrollment.Id,
            ReceivingBranchId = seed.Branch.Id,
            ReceiptNumber = "0000000001",
            Amount = 1000,
            ReceivedAt = DateTimeOffset.UtcNow,
            CreatedAt = DateTimeOffset.UtcNow
        };
        db.Payments.Add(payment1);
        await db.SaveChangesAsync();

        db.ChangeTracker.Clear();
        var reloaded = await db.Payments.SingleAsync(p => p.Id == payment1.Id);
        Assert.Equal("0000000001", reloaded.ReceiptNumber);

        var duplicateReceiptPayment = new Payment
        {
            StudentId = seed.Student.Id,
            EnrollmentId = seed.Enrollment.Id,
            ReceivingBranchId = seed.Branch.Id,
            ReceiptNumber = "0000000001",
            Amount = 500,
            ReceivedAt = DateTimeOffset.UtcNow,
            CreatedAt = DateTimeOffset.UtcNow
        };
        db.Payments.Add(duplicateReceiptPayment);

        var ex = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        var pgEx = Assert.IsType<PostgresException>(ex.InnerException);
        Assert.Equal(PostgresErrorCodes.UniqueViolation, pgEx.SqlState);
    }

    [Fact]
    public async Task PaymentReversal_UniquePerPayment_EnforcedByPostgreSql()
    {
        await using var db = _fixture.CreateContext();
        var seed = await SeedEnrolledStudentAsync(db, branchCode: "11");

        var payment = new Payment
        {
            StudentId = seed.Student.Id,
            EnrollmentId = seed.Enrollment.Id,
            ReceivingBranchId = seed.Branch.Id,
            ReceiptNumber = "1100000001",
            Amount = 1200,
            ReceivedAt = DateTimeOffset.UtcNow,
            CreatedAt = DateTimeOffset.UtcNow
        };
        db.Payments.Add(payment);
        await db.SaveChangesAsync();

        db.PaymentReversals.Add(new PaymentReversal
        {
            PaymentId = payment.Id,
            StudentId = seed.Student.Id,
            EnrollmentId = seed.Enrollment.Id,
            OriginalBranchId = seed.Branch.Id,
            Amount = 1200,
            Reason = "First reversal",
            ReversedAt = DateTimeOffset.UtcNow
        });
        await db.SaveChangesAsync();

        db.ChangeTracker.Clear();
        db.PaymentReversals.Add(new PaymentReversal
        {
            PaymentId = payment.Id,
            StudentId = seed.Student.Id,
            EnrollmentId = seed.Enrollment.Id,
            OriginalBranchId = seed.Branch.Id,
            Amount = 1200,
            Reason = "Duplicate reversal",
            ReversedAt = DateTimeOffset.UtcNow
        });

        var ex = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        var pgEx = Assert.IsType<PostgresException>(ex.InnerException);
        Assert.Equal(PostgresErrorCodes.UniqueViolation, pgEx.SqlState);
    }

    [Theory]
    [InlineData(0L)]
    [InlineData(-500L)]
    public async Task PositivePaymentConstraint_RejectsZeroOrNegativeAmount(long invalidAmount)
    {
        await using var db = _fixture.CreateContext();
        var seed = await SeedEnrolledStudentAsync(db, branchCode: invalidAmount == 0 ? "12" : "13");

        db.Payments.Add(new Payment
        {
            StudentId = seed.Student.Id,
            EnrollmentId = seed.Enrollment.Id,
            ReceivingBranchId = seed.Branch.Id,
            ReceiptNumber = $"{seed.Branch.Code}00000001",
            Amount = invalidAmount,
            ReceivedAt = DateTimeOffset.UtcNow,
            CreatedAt = DateTimeOffset.UtcNow
        });

        var ex = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        var pgEx = Assert.IsType<PostgresException>(ex.InnerException);
        Assert.Equal(PostgresErrorCodes.CheckViolation, pgEx.SqlState);
    }

    [Theory]
    [InlineData(-0.01)]
    [InlineData(100.01)]
    public async Task DiscountRangeConstraint_RejectsOutOfRangePercentages(decimal invalidDiscount)
    {
        await using var db = _fixture.CreateContext();
        var suffix = Guid.NewGuid().ToString("N")[..6];
        var branch = await CreateBranchAsync(db, invalidDiscount < 0 ? "14" : "15");
        var program = await CreateProgramWithCourseAsync(db, suffix);

        var student = new Student
        {
            Name = "Discount Test " + suffix,
            MobileNumber = "017" + Random.Shared.Next(10000000, 99999999),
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
            TotalFee = 10000,
            DiscountPercent = invalidDiscount,
            TotalDiscount = 0,
            TotalPayable = 10000,
            EnrolledAt = DateTimeOffset.UtcNow
        });

        var ex = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        var pgEx = Assert.IsType<PostgresException>(ex.InnerException);
        Assert.Equal(PostgresErrorCodes.CheckViolation, pgEx.SqlState);
    }

    [Fact]
    public async Task RestrictedFinancialDeletes_PreventDeletingReferencedEntities()
    {
        await using var db = _fixture.CreateContext();
        var seed = await SeedEnrolledStudentAsync(db, branchCode: "16");

        var payment = new Payment
        {
            StudentId = seed.Student.Id,
            EnrollmentId = seed.Enrollment.Id,
            ReceivingBranchId = seed.Branch.Id,
            ReceiptNumber = "1600000001",
            Amount = 1000,
            ReceivedAt = DateTimeOffset.UtcNow,
            CreatedAt = DateTimeOffset.UtcNow
        };
        db.Payments.Add(payment);
        await db.SaveChangesAsync();

        db.ChangeTracker.Clear();

        // Attempting to delete student with enrollment/payment must fail FK restrict
        db.Students.Remove(new Student { Id = seed.Student.Id });
        var studentEx = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        Assert.Equal(PostgresErrorCodes.ForeignKeyViolation, Assert.IsType<PostgresException>(studentEx.InnerException).SqlState);

        db.ChangeTracker.Clear();

        // Attempting to delete course referenced by enrollment_courses must fail FK restrict
        db.Courses.Remove(new Course { Id = seed.Course.Id });
        var courseEx = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        Assert.Equal(PostgresErrorCodes.ForeignKeyViolation, Assert.IsType<PostgresException>(courseEx.InnerException).SqlState);

        db.ChangeTracker.Clear();

        // Attempting to delete branch with counter/enrollment/payment must fail FK restrict
        db.Branches.Remove(new Branch { Id = seed.Branch.Id });
        var branchEx = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        Assert.Equal(PostgresErrorCodes.ForeignKeyViolation, Assert.IsType<PostgresException>(branchEx.InnerException).SqlState);
    }

    [Fact]
    public async Task CourseFeeUpdate_DoesNotChangeExistingEnrollmentSnapshots()
    {
        await using var db = _fixture.CreateContext();
        var seed = await SeedEnrolledStudentAsync(db, branchCode: "17");

        var course = await db.Courses.SingleAsync(c => c.Id == seed.Course.Id);
        course.Fee = 25000;
        course.UpdatedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync();

        db.ChangeTracker.Clear();
        var enrollment = await db.Enrollments
            .Include(e => e.Courses)
            .SingleAsync(e => e.Id == seed.Enrollment.Id);

        Assert.Equal(10000L, enrollment.TotalFee);
        Assert.Equal(9000L, enrollment.TotalPayable);
        var snapCourse = Assert.Single(enrollment.Courses);
        Assert.Equal(10000L, snapCourse.FeeSnapshot);
        Assert.Equal(1000L, snapCourse.AllocatedDiscount);
        Assert.Equal(9000L, snapCourse.PayableAmount);
    }

    [Fact]
    public async Task IdempotencyRecord_UniqueScope_EnforcedByPostgreSql()
    {
        await using var db = _fixture.CreateContext();
        var key = Guid.NewGuid().ToString("N");

        db.IdempotencyRecords.Add(new IdempotencyRecord
        {
            OperationType = "PAYMENT",
            ResourceId = "101",
            IdempotencyKey = key,
            RequestHash = new string('a', 64),
            StatusCode = 201,
            ResponseBody = "{\"id\":1}",
            CreatedAt = DateTimeOffset.UtcNow
        });
        await db.SaveChangesAsync();

        db.IdempotencyRecords.Add(new IdempotencyRecord
        {
            OperationType = "PAYMENT",
            ResourceId = "101",
            IdempotencyKey = key,
            RequestHash = new string('b', 64),
            StatusCode = 201,
            ResponseBody = "{\"id\":2}",
            CreatedAt = DateTimeOffset.UtcNow
        });

        var ex = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        Assert.Equal(PostgresErrorCodes.UniqueViolation, Assert.IsType<PostgresException>(ex.InnerException).SqlState);
    }

    private static async Task<Branch> CreateBranchAsync(AppDbContext db, string code)
    {
        var branch = new Branch
        {
            Code = code,
            Name = $"Branch {code} {Guid.NewGuid():N}",
            CreatedAt = DateTimeOffset.UtcNow,
            ReceiptCounter = new BranchReceiptCounter { LastNumber = 0 }
        };
        db.Branches.Add(branch);
        await db.SaveChangesAsync();
        return branch;
    }

    private static async Task<ProgramEntity> CreateProgramWithCourseAsync(AppDbContext db, string suffix)
    {
        var program = new ProgramEntity
        {
            Name = "Program " + suffix,
            CreatedAt = DateTimeOffset.UtcNow,
            Courses =
            [
                new Course
                {
                    Name = "Course " + suffix,
                    Fee = 10000,
                    UpdatedAt = DateTimeOffset.UtcNow
                }
            ]
        };
        db.Programs.Add(program);
        await db.SaveChangesAsync();
        return program;
    }

    private static async Task<(Branch Branch, ProgramEntity Program, Course Course, Student Student, Enrollment Enrollment)>
        SeedEnrolledStudentAsync(AppDbContext db, string branchCode)
    {
        var suffix = Guid.NewGuid().ToString("N")[..6];
        var branch = await CreateBranchAsync(db, branchCode);
        var program = await CreateProgramWithCourseAsync(db, suffix);
        var course = program.Courses.Single();

        var student = new Student
        {
            Name = "Student " + suffix,
            MobileNumber = "018" + Random.Shared.Next(10000000, 99999999),
            CreatedAt = DateTimeOffset.UtcNow
        };
        db.Students.Add(student);
        await db.SaveChangesAsync();

        var enrollment = new Enrollment
        {
            StudentId = student.Id,
            AdmissionBranchId = branch.Id,
            ProgramId = program.Id,
            ProgramNameSnapshot = program.Name,
            TotalFee = 10000,
            DiscountPercent = 10.00m,
            TotalDiscount = 1000,
            TotalPayable = 9000,
            EnrolledAt = DateTimeOffset.UtcNow,
            Courses =
            [
                new EnrollmentCourse
                {
                    CourseId = course.Id,
                    CourseNameSnapshot = course.Name,
                    FeeSnapshot = 10000,
                    AllocatedDiscount = 1000,
                    PayableAmount = 9000
                }
            ]
        };
        db.Enrollments.Add(enrollment);
        await db.SaveChangesAsync();

        return (branch, program, course, student, enrollment);
    }
}
