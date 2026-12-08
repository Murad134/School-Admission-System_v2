using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace StudentFeeLedger.Api.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "branches",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    code = table.Column<string>(type: "varchar(2)", maxLength: 2, nullable: false),
                    name = table.Column<string>(type: "varchar(150)", maxLength: 150, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_branches", x => x.id);
                    table.CheckConstraint("ck_branches_code_digits", "code ~ '^[0-9]{2}$'");
                    table.CheckConstraint("ck_branches_name_nonblank", "length(btrim(name)) > 0");
                });

            migrationBuilder.CreateTable(
                name: "idempotency_records",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    operation_type = table.Column<string>(type: "varchar(50)", maxLength: 50, nullable: false),
                    resource_id = table.Column<string>(type: "varchar(100)", maxLength: 100, nullable: false),
                    idempotency_key = table.Column<string>(type: "varchar(128)", maxLength: 128, nullable: false),
                    request_hash = table.Column<string>(type: "char(64)", maxLength: 64, nullable: false),
                    status_code = table.Column<int>(type: "integer", nullable: false),
                    response_body = table.Column<string>(type: "jsonb", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_idempotency_records", x => x.id);
                    table.CheckConstraint("ck_idempotency_nonblank", "length(btrim(operation_type)) > 0 AND length(btrim(resource_id)) > 0 AND length(btrim(idempotency_key)) > 0");
                });

            migrationBuilder.CreateTable(
                name: "programs",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    name = table.Column<string>(type: "varchar(150)", maxLength: 150, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_programs", x => x.id);
                    table.CheckConstraint("ck_programs_name_nonblank", "length(btrim(name)) > 0");
                });

            migrationBuilder.CreateTable(
                name: "students",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    name = table.Column<string>(type: "varchar(150)", maxLength: 150, nullable: false),
                    mobile_number = table.Column<string>(type: "varchar(30)", maxLength: 30, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_students", x => x.id);
                    table.CheckConstraint("ck_students_mobile_nonblank", "length(btrim(mobile_number)) > 0");
                    table.CheckConstraint("ck_students_name_nonblank", "length(btrim(name)) > 0");
                });

            migrationBuilder.CreateTable(
                name: "branch_receipt_counters",
                columns: table => new
                {
                    branch_id = table.Column<long>(type: "bigint", nullable: false),
                    last_number = table.Column<long>(type: "bigint", nullable: false, defaultValue: 0L)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_branch_receipt_counters", x => x.branch_id);
                    table.CheckConstraint("ck_branch_receipt_counters_range", "last_number >= 0 AND last_number <= 99999999");
                    table.ForeignKey(
                        name: "FK_branch_receipt_counters_branches_branch_id",
                        column: x => x.branch_id,
                        principalTable: "branches",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "courses",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    program_id = table.Column<long>(type: "bigint", nullable: false),
                    name = table.Column<string>(type: "varchar(150)", maxLength: 150, nullable: false),
                    fee = table.Column<long>(type: "bigint", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_courses", x => x.id);
                    table.CheckConstraint("ck_courses_fee_positive", "fee > 0");
                    table.CheckConstraint("ck_courses_name_nonblank", "length(btrim(name)) > 0");
                    table.ForeignKey(
                        name: "FK_courses_programs_program_id",
                        column: x => x.program_id,
                        principalTable: "programs",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "enrollments",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    student_id = table.Column<long>(type: "bigint", nullable: false),
                    admission_branch_id = table.Column<long>(type: "bigint", nullable: false),
                    program_id = table.Column<long>(type: "bigint", nullable: false),
                    program_name_snapshot = table.Column<string>(type: "varchar(150)", maxLength: 150, nullable: false),
                    total_fee = table.Column<long>(type: "bigint", nullable: false),
                    discount_percent = table.Column<decimal>(type: "numeric(5,2)", nullable: false),
                    total_discount = table.Column<long>(type: "bigint", nullable: false),
                    total_payable = table.Column<long>(type: "bigint", nullable: false),
                    enrolled_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_enrollments", x => x.id);
                    table.CheckConstraint("ck_enrollments_discount_range", "discount_percent >= 0 AND discount_percent <= 100");
                    table.CheckConstraint("ck_enrollments_totals", "total_fee > 0 AND total_discount >= 0 AND total_discount <= total_fee AND total_payable = total_fee - total_discount");
                    table.ForeignKey(
                        name: "FK_enrollments_branches_admission_branch_id",
                        column: x => x.admission_branch_id,
                        principalTable: "branches",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_enrollments_programs_program_id",
                        column: x => x.program_id,
                        principalTable: "programs",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_enrollments_students_student_id",
                        column: x => x.student_id,
                        principalTable: "students",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "enrollment_courses",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    enrollment_id = table.Column<long>(type: "bigint", nullable: false),
                    course_id = table.Column<long>(type: "bigint", nullable: false),
                    course_name_snapshot = table.Column<string>(type: "varchar(150)", maxLength: 150, nullable: false),
                    fee_snapshot = table.Column<long>(type: "bigint", nullable: false),
                    allocated_discount = table.Column<long>(type: "bigint", nullable: false),
                    payable_amount = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_enrollment_courses", x => x.id);
                    table.CheckConstraint("ck_enrollment_courses_amounts", "fee_snapshot > 0 AND allocated_discount >= 0 AND allocated_discount <= fee_snapshot AND payable_amount = fee_snapshot - allocated_discount");
                    table.ForeignKey(
                        name: "FK_enrollment_courses_courses_course_id",
                        column: x => x.course_id,
                        principalTable: "courses",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_enrollment_courses_enrollments_enrollment_id",
                        column: x => x.enrollment_id,
                        principalTable: "enrollments",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "payments",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    student_id = table.Column<long>(type: "bigint", nullable: false),
                    enrollment_id = table.Column<long>(type: "bigint", nullable: false),
                    receiving_branch_id = table.Column<long>(type: "bigint", nullable: false),
                    receipt_number = table.Column<string>(type: "varchar(10)", maxLength: 10, nullable: false),
                    amount = table.Column<long>(type: "bigint", nullable: false),
                    received_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_payments", x => x.id);
                    table.CheckConstraint("ck_payments_amount_positive", "amount > 0");
                    table.CheckConstraint("ck_payments_receipt_digits", "receipt_number ~ '^[0-9]{10}$'");
                    table.ForeignKey(
                        name: "FK_payments_branches_receiving_branch_id",
                        column: x => x.receiving_branch_id,
                        principalTable: "branches",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_payments_enrollments_enrollment_id",
                        column: x => x.enrollment_id,
                        principalTable: "enrollments",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_payments_students_student_id",
                        column: x => x.student_id,
                        principalTable: "students",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "payment_reversals",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    payment_id = table.Column<long>(type: "bigint", nullable: false),
                    student_id = table.Column<long>(type: "bigint", nullable: false),
                    enrollment_id = table.Column<long>(type: "bigint", nullable: false),
                    original_branch_id = table.Column<long>(type: "bigint", nullable: false),
                    amount = table.Column<long>(type: "bigint", nullable: false),
                    reason = table.Column<string>(type: "text", nullable: false),
                    reversed_at = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_payment_reversals", x => x.id);
                    table.CheckConstraint("ck_payment_reversals_amount_positive", "amount > 0");
                    table.CheckConstraint("ck_payment_reversals_reason_nonblank", "length(btrim(reason)) > 0");
                    table.ForeignKey(
                        name: "FK_payment_reversals_branches_original_branch_id",
                        column: x => x.original_branch_id,
                        principalTable: "branches",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_payment_reversals_enrollments_enrollment_id",
                        column: x => x.enrollment_id,
                        principalTable: "enrollments",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_payment_reversals_payments_payment_id",
                        column: x => x.payment_id,
                        principalTable: "payments",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_payment_reversals_students_student_id",
                        column: x => x.student_id,
                        principalTable: "students",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "uq_branches_code",
                table: "branches",
                column: "code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_courses_program_id",
                table: "courses",
                column: "program_id");

            migrationBuilder.CreateIndex(
                name: "IX_enrollment_courses_course_id",
                table: "enrollment_courses",
                column: "course_id");

            migrationBuilder.CreateIndex(
                name: "uq_enrollment_courses_enrollment_course",
                table: "enrollment_courses",
                columns: new[] { "enrollment_id", "course_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_enrollments_admission_branch_program",
                table: "enrollments",
                columns: new[] { "admission_branch_id", "program_id" });

            migrationBuilder.CreateIndex(
                name: "IX_enrollments_program_id",
                table: "enrollments",
                column: "program_id");

            migrationBuilder.CreateIndex(
                name: "uq_enrollments_student_id",
                table: "enrollments",
                column: "student_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_idempotency_created_at",
                table: "idempotency_records",
                column: "created_at");

            migrationBuilder.CreateIndex(
                name: "uq_idempotency_scope_key",
                table: "idempotency_records",
                columns: new[] { "operation_type", "resource_id", "idempotency_key" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_payment_reversals_branch_reversed_at",
                table: "payment_reversals",
                columns: new[] { "original_branch_id", "reversed_at" });

            migrationBuilder.CreateIndex(
                name: "ix_payment_reversals_enrollment_id",
                table: "payment_reversals",
                column: "enrollment_id");

            migrationBuilder.CreateIndex(
                name: "IX_payment_reversals_student_id",
                table: "payment_reversals",
                column: "student_id");

            migrationBuilder.CreateIndex(
                name: "uq_payment_reversals_payment_id",
                table: "payment_reversals",
                column: "payment_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_payments_branch_received_at",
                table: "payments",
                columns: new[] { "receiving_branch_id", "received_at" });

            migrationBuilder.CreateIndex(
                name: "ix_payments_enrollment_id",
                table: "payments",
                column: "enrollment_id");

            migrationBuilder.CreateIndex(
                name: "ix_payments_student_id",
                table: "payments",
                column: "student_id");

            migrationBuilder.CreateIndex(
                name: "uq_payments_receipt_number",
                table: "payments",
                column: "receipt_number",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_students_name",
                table: "students",
                column: "name");

            migrationBuilder.CreateIndex(
                name: "uq_students_mobile_number",
                table: "students",
                column: "mobile_number",
                unique: true);

            migrationBuilder.Sql(
                "CREATE UNIQUE INDEX ix_branches_name_lower ON branches (lower(name));");
            migrationBuilder.Sql(
                "CREATE UNIQUE INDEX ix_programs_name_lower ON programs (lower(name));");
            migrationBuilder.Sql(
                "CREATE UNIQUE INDEX ix_courses_program_name_lower ON courses (program_id, lower(name));");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP INDEX IF EXISTS ix_courses_program_name_lower;");
            migrationBuilder.Sql("DROP INDEX IF EXISTS ix_programs_name_lower;");
            migrationBuilder.Sql("DROP INDEX IF EXISTS ix_branches_name_lower;");

            migrationBuilder.DropTable(
                name: "branch_receipt_counters");

            migrationBuilder.DropTable(
                name: "enrollment_courses");

            migrationBuilder.DropTable(
                name: "idempotency_records");

            migrationBuilder.DropTable(
                name: "payment_reversals");

            migrationBuilder.DropTable(
                name: "courses");

            migrationBuilder.DropTable(
                name: "payments");

            migrationBuilder.DropTable(
                name: "enrollments");

            migrationBuilder.DropTable(
                name: "branches");

            migrationBuilder.DropTable(
                name: "programs");

            migrationBuilder.DropTable(
                name: "students");
        }
    }
}
