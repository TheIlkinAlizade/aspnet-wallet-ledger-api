namespace WalletLedger.Application.Review;

public interface ITransferReviewService
{
    Task<ReviewTransferPage> ListPendingAsync(Guid? after, int limit, CancellationToken cancellationToken);

    Task<ReviewTransferView> ApproveAsync(
        Guid reviewerUserId, Guid transferId, string? note, CancellationToken cancellationToken);

    Task<ReviewTransferView> RejectAsync(
        Guid reviewerUserId, Guid transferId, string? note, CancellationToken cancellationToken);
}