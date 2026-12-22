using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using WalletLedger.Api.Authentication;
using WalletLedger.Api.Authorization;
using WalletLedger.Api.Contracts.Admin;
using WalletLedger.Application.Review;

namespace WalletLedger.Api.Controllers;

[ApiController]
[Authorize(Policy = Policies.AdminOnly)]
[Route("api/admin/transfers")]
public sealed class AdminTransfersController(ITransferReviewService reviews) : ControllerBase
{
    [HttpGet("pending")]
    public async Task<ActionResult<PendingTransfersResponse>> ListPending(
        [FromQuery] PendingTransfersQuery query, CancellationToken cancellationToken)
    {
        var page = await reviews.ListPendingAsync(query.After, query.Limit, cancellationToken);
        return Ok(PendingTransfersResponse.From(page));
    }

    [HttpPost("{id:guid}/approve")]
    public async Task<ActionResult<AdminTransferResponse>> Approve(
        Guid id,
        [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] ReviewDecisionRequest? request,
        CancellationToken cancellationToken)
    {
        var transfer = await reviews.ApproveAsync(User.GetUserId(), id, request?.Note, cancellationToken);
        return Ok(AdminTransferResponse.From(transfer));
    }

    [HttpPost("{id:guid}/reject")]
    public async Task<ActionResult<AdminTransferResponse>> Reject(
        Guid id,
        [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] ReviewDecisionRequest? request,
        CancellationToken cancellationToken)
    {
        var transfer = await reviews.RejectAsync(User.GetUserId(), id, request?.Note, cancellationToken);
        return Ok(AdminTransferResponse.From(transfer));
    }
}