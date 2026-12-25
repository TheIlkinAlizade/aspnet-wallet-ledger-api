using Microsoft.AspNetCore.Mvc;
using WalletLedger.Api.Authentication;
using WalletLedger.Api.Contracts.Statements;
using WalletLedger.Application.Statements;

namespace WalletLedger.Api.Controllers;

[ApiController]
[Route("api/accounts/{accountId:guid}/statements")]
public sealed class AccountStatementsController(IStatementService statements) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<StatementListResponse>> List(
        Guid accountId, [FromQuery] StatementsRequest request, CancellationToken cancellationToken)
    {
        var query = new StatementQuery(accountId, request.From, request.To, request.After, request.Limit);
        var page = await statements.ListAsync(User.GetUserId(), query, cancellationToken);
        return Ok(StatementListResponse.From(page));
    }

    [HttpGet("{day}")]
    public async Task<ActionResult<StatementResponse>> Get(
        Guid accountId, DateOnly day, CancellationToken cancellationToken)
    {
        var statement = await statements.GetAsync(User.GetUserId(), accountId, day, cancellationToken);
        return Ok(StatementResponse.From(statement));
    }
}