using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WalletLedger.Api.Authentication;
using WalletLedger.Api.Authorization;
using WalletLedger.Api.Contracts.Admin;
using WalletLedger.Application.Exceptions;
using WalletLedger.Application.Reconciliation;

namespace WalletLedger.Api.Controllers;

[ApiController]
[Authorize(Policy = Policies.AdminOnly)]
[Route("api/admin/reconciliation")]
public sealed class AdminReconciliationController(IReconciliationRunService runs) : ControllerBase
{
    [HttpGet("latest")]
    public async Task<ActionResult<ReconciliationRunResponse>> Latest(CancellationToken cancellationToken)
    {
        var run = await runs.GetLatestAsync(cancellationToken);
        return Ok(ReconciliationRunResponse.From(run));
    }

    [HttpGet("runs")]
    public async Task<ActionResult<IReadOnlyList<ReconciliationRunSummaryResponse>>> List(
        [FromQuery] RecentRunsQuery query, CancellationToken cancellationToken)
    {
        var summaries = await runs.ListRecentAsync(query.Limit, cancellationToken);
        return Ok(summaries.Select(ReconciliationRunSummaryResponse.From).ToList());
    }

    [HttpGet("runs/{id:guid}")]
    public async Task<ActionResult<ReconciliationRunResponse>> Get(Guid id, CancellationToken cancellationToken)
    {
        var run = await runs.GetAsync(id, cancellationToken);
        return Ok(ReconciliationRunResponse.From(run));
    }

    [HttpPost("runs")]
    public async Task<ActionResult<ReconciliationRunResponse>> Trigger(CancellationToken cancellationToken)
    {
        var run = await runs.RunAndRecordAsync(User.GetUserId(), cancellationToken)
                  ?? throw new ConflictException("A reconciliation run is already in progress.");

        return CreatedAtAction(nameof(Get), new { id = run.Id }, ReconciliationRunResponse.From(run));
    }
}