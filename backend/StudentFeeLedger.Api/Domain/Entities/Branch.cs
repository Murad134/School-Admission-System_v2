namespace StudentFeeLedger.Api.Domain.Entities;

public sealed class Branch
{
    public long Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; set; }

    public BranchReceiptCounter? ReceiptCounter { get; set; }
}
