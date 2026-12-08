namespace StudentFeeLedger.Api.Domain.Entities;

public sealed class PaymentReversal
{
    public long Id { get; set; }
    public long PaymentId { get; set; }
    public long StudentId { get; set; }
    public long EnrollmentId { get; set; }
    public long OriginalBranchId { get; set; }
    public long Amount { get; set; }
    public string Reason { get; set; } = string.Empty;
    public DateTimeOffset ReversedAt { get; set; }

    public Payment? Payment { get; set; }
    public Student? Student { get; set; }
    public Enrollment? Enrollment { get; set; }
    public Branch? OriginalBranch { get; set; }
}
