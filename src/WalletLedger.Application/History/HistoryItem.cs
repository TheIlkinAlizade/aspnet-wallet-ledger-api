using WalletLedger.Domain;

namespace WalletLedger.Application.History;

public sealed record HistoryItem(
    Guid EntryId,
    Guid TransactionId,
    LedgerTransactionType Type,
    Money Amount,
    DateTimeOffset CreatedAt);