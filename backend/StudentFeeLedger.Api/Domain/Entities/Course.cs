namespace StudentFeeLedger.Api.Domain.Entities;

public sealed class Course
{
    public long Id { get; set; }
    public long ProgramId { get; set; }
    public string Name { get; set; } = string.Empty;
    public long Fee { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }

    public Program? Program { get; set; }
}
