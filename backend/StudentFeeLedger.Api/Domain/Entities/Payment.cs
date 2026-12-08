namespace StudentFeeLedger.Api.Domain.Entities;

public sealed class Payment
{
    public long Id { get; set; }
    public long StudentId { get; set; }
    public long EnrollmentId { get; set; }
    public long ReceivingBranchId { get; set; }
    public string ReceiptNumber { get; set; } = string.Empty;
    public long Amount { get; set; }
    public DateTimeOffset ReceivedAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; }

    public Student? Student { get; set; }
    public Enrollment? Enrollment { get; set; }
    public Branch? ReceivingBranch { get; set; }
    public PaymentReversal? Reversal { get; set; }
}
