namespace WalletLedger.Domain;

public sealed record VelocityVerdict(IReadOnlyList<VelocityReason> Reasons)
{
    public bool IsFlagged => Reasons.Count > 0;

    public string Describe() => string.Join(",", Reasons);
}