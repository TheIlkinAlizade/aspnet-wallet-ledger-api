using Microsoft.AspNetCore.Mvc;
using WalletLedger.Api.Authentication;
using WalletLedger.Api.Contracts.Transfers;
using WalletLedger.Api.Idempotency;
using WalletLedger.Application.Transfers;
using WalletLedger.Domain;

namespace WalletLedger.Api.Controllers;

[ApiController]
[Route("api/transfers")]
public sealed class TransfersController(ITransferService transfers) : ControllerBase
{
    [Idempotent]
    [HttpPost]
    public async Task<ActionResult<TransferResponse>> Create(
        TransferRequest request, CancellationToken cancellationToken)
    {
        var transfer = await transfers.TransferAsync(
            User.GetUserId(),
            request.SourceAccountId!.Value,
            request.DestinationAccountId!.Value,
            request.Amount,
            cancellationToken);

        var statusCode = transfer.Status == TransferStatus.PendingReview
            ? StatusCodes.Status202Accepted
            : StatusCodes.Status201Created;

        return StatusCode(statusCode, TransferResponse.From(transfer));
    }
}