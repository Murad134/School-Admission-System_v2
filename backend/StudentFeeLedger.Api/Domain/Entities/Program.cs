namespace StudentFeeLedger.Api.Domain.Entities;

public sealed class Program
{
    public long Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; set; }

    public ICollection<Course> Courses { get; set; } = new List<Course>();
}
