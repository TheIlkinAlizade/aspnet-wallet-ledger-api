namespace WalletLedger.Application.History;

public sealed record HistoryPage(IReadOnlyList<HistoryItem> Items, Guid? NextCursor);