namespace StudentFeeLedger.Api.Domain.Entities;

public sealed class Enrollment
{
    public long Id { get; set; }
    public long StudentId { get; set; }
    public long AdmissionBranchId { get; set; }
    public long ProgramId { get; set; }
    public string ProgramNameSnapshot { get; set; } = string.Empty;
    public long TotalFee { get; set; }
    public decimal DiscountPercent { get; set; }
    public long TotalDiscount { get; set; }
    public long TotalPayable { get; set; }
    public DateTimeOffset EnrolledAt { get; set; }

    public Student? Student { get; set; }
    public Branch? AdmissionBranch { get; set; }
    public Program? Program { get; set; }
    public ICollection<EnrollmentCourse> Courses { get; set; } = new List<EnrollmentCourse>();
    public ICollection<Payment> Payments { get; set; } = new List<Payment>();
    public ICollection<PaymentReversal> Reversals { get; set; } = new List<PaymentReversal>();
}
