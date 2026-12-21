using WalletLedger.Domain;

namespace WalletLedger.Application.History;

public sealed record HistoryQuery(
    Guid AccountId,
    LedgerTransactionType? Type,
    HistoryDirection? Direction,
    DateTimeOffset? From,
    DateTimeOffset? To,
    Guid? After,
    int Limit);