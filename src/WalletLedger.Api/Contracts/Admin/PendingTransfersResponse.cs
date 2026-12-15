using WalletLedger.Application.Review;

namespace WalletLedger.Api.Contracts.Admin;

public sealed record PendingTransfersResponse(IReadOnlyList<AdminTransferResponse> Items, Guid? NextCursor)
{
    public static PendingTransfersResponse From(ReviewTransferPage page) =>
        new(page.Items.Select(AdminTransferResponse.From).ToList(), page.NextCursor);
}