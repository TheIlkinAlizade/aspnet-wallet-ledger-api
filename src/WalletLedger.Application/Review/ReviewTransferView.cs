using WalletLedger.Domain;

namespace WalletLedger.Application.Review;

public sealed record ReviewTransferView(
    Guid Id,
    Guid SourceAccountId,
    Guid DestinationAccountId,
    Money Amount,
    TransferStatus Status,
    string? FlagReason,
    DateTimeOffset CreatedAt,
    DateTimeOffset? ReviewedAt,
    string? ReviewNote)
{
    public static ReviewTransferView From(Transfer transfer) => new(
        transfer.Id,
        transfer.SourceAccountId,
        transfer.DestinationAccountId,
        transfer.Amount,
        transfer.Status,
        transfer.FlagReason,
        transfer.CreatedAt,
        transfer.ReviewedAt,
        transfer.ReviewNote);
}