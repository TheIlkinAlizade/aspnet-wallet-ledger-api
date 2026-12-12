namespace WalletLedger.Domain;

public readonly record struct VelocityActivity(int TransferCount, long TotalMinorUnits)
{
    public static VelocityActivity None => default;
}