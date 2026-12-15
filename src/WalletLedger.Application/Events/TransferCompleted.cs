using WalletLedger.Domain;

namespace WalletLedger.Application.Events;

public sealed record TransferCompleted(
    Guid TransferId,
    Guid SourceAccountId,
    Guid DestinationAccountId,
    string Currency,
    long AmountMinorUnits,
    DateTimeOffset OccurredAt)
{
    public const string TypeName = "TransferCompleted";

    public static TransferCompleted From(Transfer transfer) => new(
        transfer.Id,
        transfer.SourceAccountId,
        transfer.DestinationAccountId,
        transfer.Currency.Code,
        transfer.AmountMinorUnits,
        transfer.CreatedAt);

    public static TransferCompleted FromApproved(Transfer transfer) => new(
        transfer.Id,
        transfer.SourceAccountId,
        transfer.DestinationAccountId,
        transfer.Currency.Code,
        transfer.AmountMinorUnits,
        transfer.ReviewedAt!.Value);
}