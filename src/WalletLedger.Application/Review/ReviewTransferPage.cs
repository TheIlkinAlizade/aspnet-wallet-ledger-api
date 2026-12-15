namespace WalletLedger.Application.Review;

public sealed record ReviewTransferPage(IReadOnlyList<ReviewTransferView> Items, Guid? NextCursor);