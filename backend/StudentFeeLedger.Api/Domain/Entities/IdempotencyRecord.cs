namespace StudentFeeLedger.Api.Domain.Entities;

public sealed class IdempotencyRecord
{
    public long Id { get; set; }
    public string OperationType { get; set; } = string.Empty;
    public string ResourceId { get; set; } = string.Empty;
    public string IdempotencyKey { get; set; } = string.Empty;
    public string RequestHash { get; set; } = string.Empty;
    public int StatusCode { get; set; }
    public string ResponseBody { get; set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; set; }
}
