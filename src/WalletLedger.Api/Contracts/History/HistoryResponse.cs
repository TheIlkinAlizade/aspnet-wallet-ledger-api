using WalletLedger.Application.History;

namespace WalletLedger.Api.Contracts.History;

public sealed record TransactionResponse(
    Guid EntryId,
    Guid TransactionId,
    string Type,
    string Direction,
    string Currency,
    long AmountMinorUnits,
    string Amount,
    DateTimeOffset CreatedAt)
{
    public static TransactionResponse From(HistoryItem item) => new(
        item.EntryId,
        item.TransactionId,
        item.Type.ToString(),
        item.Amount.IsPositive ? nameof(HistoryDirection.Credit) : nameof(HistoryDirection.Debit),
        item.Amount.Currency.Code,
        item.Amount.MinorUnits,
        item.Amount.ToAmountString(),
        item.CreatedAt);
}

public sealed record HistoryResponse(IReadOnlyList<TransactionResponse> Items, Guid? NextCursor)
{
    public static HistoryResponse From(HistoryPage page) =>
        new(page.Items.Select(TransactionResponse.From).ToList(), page.NextCursor);
}