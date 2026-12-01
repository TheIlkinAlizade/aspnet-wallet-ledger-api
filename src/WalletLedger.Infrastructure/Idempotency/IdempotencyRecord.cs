namespace WalletLedger.Infrastructure.Idempotency;

public sealed class IdempotencyRecord
{
    public Guid UserId { get; init; }
    public string Key { get; init; } = string.Empty;
    public string RequestHash { get; init; } = string.Empty;
    public int ResponseStatusCode { get; set; }
    public string ResponseBody { get; set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; init; }
    public DateTimeOffset ExpiresAt { get; init; }
}