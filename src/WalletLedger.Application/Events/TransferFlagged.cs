using WalletLedger.Domain;

namespace WalletLedger.Application.Events;

public sealed record TransferFlagged(
    Guid TransferId,
    Guid SourceAccountId,
    Guid DestinationAccountId,
    string Currency,
    long AmountMinorUnits,
    string Reason,
    DateTimeOffset OccurredAt)
{
    public const string TypeName = "TransferFlagged";

    public static TransferFlagged From(Transfer transfer) => new(
        transfer.Id,
        transfer.SourceAccountId,
        transfer.DestinationAccountId,
        transfer.Currency.Code,
        transfer.AmountMinorUnits,
        transfer.FlagReason!,
        transfer.CreatedAt);
}