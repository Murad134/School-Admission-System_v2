namespace StudentFeeLedger.Api.Domain.Entities;

public sealed class Student
{
    public long Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string MobileNumber { get; set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; set; }

    public Enrollment? Enrollment { get; set; }
}
