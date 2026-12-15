using WalletLedger.Application.Review;

namespace WalletLedger.Api.Contracts.Admin;

public sealed record AdminTransferResponse(
    Guid Id,
    Guid SourceAccountId,
    Guid DestinationAccountId,
    string Currency,
    long AmountMinorUnits,
    string Amount,
    string Status,
    string? FlagReason,
    DateTimeOffset CreatedAt,
    DateTimeOffset? ReviewedAt,
    string? ReviewNote)
{
    public static AdminTransferResponse From(ReviewTransferView view) => new(
        view.Id,
        view.SourceAccountId,
        view.DestinationAccountId,
        view.Amount.Currency.Code,
        view.Amount.MinorUnits,
        view.Amount.ToAmountString(),
        view.Status.ToString(),
        view.FlagReason,
        view.CreatedAt,
        view.ReviewedAt,
        view.ReviewNote);
}