using Microsoft.AspNetCore.Mvc;
using WalletLedger.Api.Authentication;
using WalletLedger.Api.Contracts.History;
using WalletLedger.Application.History;

namespace WalletLedger.Api.Controllers;

[ApiController]
[Route("api/accounts/{accountId:guid}/transactions")]
public sealed class AccountHistoryController(IHistoryService history) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<HistoryResponse>> List(
        Guid accountId, [FromQuery] HistoryRequest request, CancellationToken cancellationToken)
    {
        var query = new HistoryQuery(
            accountId, request.Type, request.Direction, request.From, request.To, request.After, request.Limit);

        var page = await history.GetAsync(User.GetUserId(), query, cancellationToken);
        return Ok(HistoryResponse.From(page));
    }
}