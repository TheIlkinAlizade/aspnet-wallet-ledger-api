using System.ComponentModel.DataAnnotations;
using WalletLedger.Application.History;
using WalletLedger.Domain;

namespace WalletLedger.Api.Contracts.History;

public sealed record HistoryRequest
{
    [EnumDataType(typeof(LedgerTransactionType))]
    public LedgerTransactionType? Type { get; init; }

    [EnumDataType(typeof(HistoryDirection))]
    public HistoryDirection? Direction { get; init; }

    public DateTimeOffset? From { get; init; }

    public DateTimeOffset? To { get; init; }

    public Guid? After { get; init; }

    [Range(1, 100)]
    public int Limit { get; init; } = 50;
}