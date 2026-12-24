using WalletLedger.Domain;

namespace WalletLedger.Infrastructure.Statements;

public sealed class Statement
{
    public Guid AccountId { get; init; }
    public DateOnly Day { get; init; }
    public Currency Currency { get; init; } = null!;
    public long OpeningMinorUnits { get; init; }
    public long CreditsMinorUnits { get; init; }
    public long DebitsMinorUnits { get; init; }
    public long ClosingMinorUnits { get; init; }
    public int EntryCount { get; init; }
    public DateTimeOffset GeneratedAt { get; init; }
}