namespace StudentFeeLedger.Api.Contracts.Students;

public sealed record EnrollStudentRequest(
    string Name,
    string MobileNumber,
    long BranchId,
    long ProgramId,
    IReadOnlyList<long> CourseIds,
    decimal DiscountPercent);

public sealed record EnrolledCourseBreakdownResponse(
    long CourseId,
    string CourseName,
    long Fee,
    long Discount,
    long Payable);

public sealed record EnrollStudentResponse(
    long Id,
    string Name,
    string MobileNumber,
    long BranchId,
    string BranchCode,
    string BranchName,
    long ProgramId,
    string ProgramName,
    long TotalFee,
    decimal DiscountPercent,
    long TotalDiscount,
    long TotalPayable,
    long TotalPaid,
    long Due,
    DateTimeOffset EnrolledAt,
    IReadOnlyList<EnrolledCourseBreakdownResponse> Courses);
