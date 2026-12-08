namespace StudentFeeLedger.Api.Domain.Entities;

public sealed class EnrollmentCourse
{
    public long Id { get; set; }
    public long EnrollmentId { get; set; }
    public long CourseId { get; set; }
    public string CourseNameSnapshot { get; set; } = string.Empty;
    public long FeeSnapshot { get; set; }
    public long AllocatedDiscount { get; set; }
    public long PayableAmount { get; set; }

    public Enrollment? Enrollment { get; set; }
    public Course? Course { get; set; }
}
