using System.ComponentModel.DataAnnotations;

namespace WalletLedger.Api.Contracts.Statements;

public sealed record StatementsRequest
{
    public DateOnly? From { get; init; }

    public DateOnly? To { get; init; }

    public DateOnly? After { get; init; }

    [Range(1, 100)]
    public int Limit { get; init; } = 31;
}