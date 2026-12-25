using WalletLedger.Domain;

namespace WalletLedger.Application.Statements;

public sealed record StatementView(
    Guid AccountId,
    DateOnly Day,
    Money Opening,
    Money Credits,
    Money Debits,
    Money Closing,
    int EntryCount,
    DateTimeOffset GeneratedAt);