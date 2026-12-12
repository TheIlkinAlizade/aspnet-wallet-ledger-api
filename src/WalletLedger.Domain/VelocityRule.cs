namespace WalletLedger.Domain;

public static class VelocityRule
{
    public static VelocityVerdict Evaluate(VelocityPolicy policy, VelocityActivity recent, Money amount)
    {
        EnsureSameCurrency(policy, amount);

        var reasons = new List<VelocityReason>();

        if (ExceedsCount(policy, recent))
        {
            reasons.Add(VelocityReason.TooManyTransfers);
        }

        if (ExceedsTotal(policy, recent, amount))
        {
            reasons.Add(VelocityReason.TotalAmountExceeded);
        }

        return new VelocityVerdict(reasons);
    }

    private static bool ExceedsCount(VelocityPolicy policy, VelocityActivity recent) =>
        recent.TransferCount >= policy.MaxTransfers;

    private static bool ExceedsTotal(VelocityPolicy policy, VelocityActivity recent, Money amount) =>
        amount.MinorUnits > policy.MaxTotalMinorUnits - recent.TotalMinorUnits;

    private static void EnsureSameCurrency(VelocityPolicy policy, Money amount)
    {
        if (policy.Currency != amount.Currency)
        {
            throw new CurrencyMismatchException(policy.Currency, amount.Currency);
        }
    }
}